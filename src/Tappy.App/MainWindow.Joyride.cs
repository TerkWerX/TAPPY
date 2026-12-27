#nullable enable
using System.Windows.Controls;
using Tappy.App.Services;
using Tappy.Core.Input;
using Tappy.Core.Joyride;
using Tappy.Core.Models;
using Tappy.Windows.Input;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBox = System.Windows.Controls.TextBox;

namespace Tappy.App;

public partial class MainWindow
{
    private sealed record SurfacePreset(string Axis, string Bands, string Rules);
    private event Action? StopJoyride;

    internal void JoyrideLab(StackPanel parent, Action<string, ControllerLayoutDefinition> add,
        Func<string, InputLayerDefinition?> lookup, Action<string, Deck> link, Dictionary<string, ControlBindingDefinition> library,
        Action<System.Windows.Window>? present = null, string? studioRoot = null)
    {
        string PathFor(string name) => System.IO.Path.Combine(studioRoot ?? StudioData.Root, name);
        var status = ToolText("");
        var root = new StackPanel();
        var dialog = ToolWindow("Joyride • rehearsal only", root);
        var body = root;
        var pages = new System.Windows.Controls.TabControl();
        StackPanel Page(string title)
        {
            var page = new StackPanel();
            pages.Items.Add(new TabItem { Header = title, Content = page });
            return page;
        }
        var simulate = Page("Rehearse");
        var instrument = Page("Steam MIDI");
        var analog = Page("Axes");
        var actions = Page("Actions");
        var visual = Page("Monitor");
        var hardware = Page("Devices");
        var reports = Page("Reports");
        var tapes = Page("Recording");
        dialog.Owner = System.Windows.Window.GetWindow(parent);
        var monitor = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        long generation = 0;
        var attached = new Dictionary<string, (JoyrideReader Reader, Deck Deck, Assignment Map)>();
        var active = new SurfacePreset("LT", "0-99=Idle 900-1000=Boost", "Pilot.A=Play Pilot.Zone_Boost=Max");
        var surface = new Surface(active.Bands, active.Rules);
        var mix = new AxisMix(active.Axis);
        var watch = new HoldWatch();
        var tape = new Recording();
        bool recording = false;
        long start = 0;
        CancellationTokenSource? playback = null;
        var rig = new Workspace();
        var voices = new Dictionary<string, SteamMidi>();
        var midiTrace = new Queue<string>();
        var midiLog = ToolText("");
        System.Windows.Automation.AutomationProperties.SetName(midiLog, "MIDI rehearsal trace");
        void TraceMidi(string name, IEnumerable<Tappy.Core.Output.MidiShortMessage> messages)
        {
            foreach (var message in messages)
            {
                midiTrace.Enqueue($"{name} • ch {message.Channel} • {message.Kind} {message.Data1} • {message.Data2}");
                if (midiTrace.Count > 20) midiTrace.Dequeue();
            }
            midiLog.Text = string.Join(Environment.NewLine, midiTrace);
        }
        void Silence()
        {
            foreach (var (name, voice) in voices) TraceMidi(name, voice.Stop());
            voices.Clear();
        }
        var sources = new Dictionary<string, string>();
        var engines = new Dictionary<string, BankRehearsal>();
        IReadOnlyList<Change> ClearSlot(string name)
        {
            if (voices.Remove(name, out var voice)) TraceMidi(name, voice.Stop());
            watch.Remove(name);
            surface.Remove(name.Split(" / ")[0]);
            sources.Remove(name);
            if (engines.Remove(name, out var engine)) engine.Dispose();
            return rig.Remove(name);
        }
        dialog.Closed += (_, _) =>
        {
            foreach (var engine in engines.Values) engine.Dispose();
            engines.Clear();
        };
        var profiles = StudioData.ReadAt<Dictionary<string, Dictionary<string, Calibration>>>(PathFor("joyride.json"));
        var decks = new Dictionary<string, Deck>();
        void Label(string text) => body.Children.Add(ToolText(text));
        TextBox Field(string label, string initial)
        {
            Label(label);
            var field = new TextBox { Text = initial };
            System.Windows.Automation.AutomationProperties.SetName(field, label);
            body.Children.Add(field);
            return field;
        }
        Label("No output • logical layouts only. Steam receiver presence does not confirm controller capabilities.");
        var selector = new ComboBox { ItemsSource = Deck.Catalog, DisplayMemberPath = "Name", SelectedIndex = 0 };
        System.Windows.Automation.AutomationProperties.SetName(selector, "Controller layout");
        body.Children.Add(selector);
        var slot = Field("Rig slot • choose a different name for each controller", "Pilot");
        Deck Selected() => (Deck)selector.SelectedItem;
        string Alias()
        {
            var name = slot.Text.Trim();
            if (name.Length is < 1 or > 40 || name.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
                throw new ArgumentException("Use 1–40 letters, digits or hyphens.");
            return name + " / " + Selected().Name;
        }
        Command(body, "Add this slot to designer", () => add(Alias(),
            ControllerLayoutDefinition.CreateGrid(Selected().Controls.Select(k => new ControlId(k)))));
        Command(body, "Link selected designer bank to this slot", () =>
        {
            link(Alias(), Selected());
            Label("Linked " + Alias() + " for this designer session.");
        });
        root.Children.Add(pages);
        body = instrument;
        Label("Steam MIDI rehearsal • no device output. Apply a neutral frame first, then try the two pads, grip and rear buttons. N = note, C = control change.");
        var savedMidi = StudioData.ReadAt<Dictionary<string, string>>(PathFor("joyride-midi.json"));
        var midiChannel = Field("Channel • 1–16", savedMidi.GetValueOrDefault("channel") ?? "1");
        var velocity = Field("Note velocity • 1–127", savedMidi.GetValueOrDefault("velocity") ?? "100");
        var noteGrid = new System.Windows.Controls.CheckBox { Content = "Enable both 4 × 4 note grids alongside XY controls", IsChecked = savedMidi.GetValueOrDefault("grid") == "1" };
        body.Children.Add(noteGrid);
        var midiMap = Field("Control assignments • remove any unused entries", savedMidi.GetValueOrDefault("map") ?? SteamMidi.DefaultMap);
        midiMap.TextWrapping = System.Windows.TextWrapping.Wrap;
        midiMap.AcceptsReturn = true;
        midiMap.Height = 125;
        midiMap.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        string? appliedMap = null;
        int appliedChannel = 1;
        int appliedVelocity = 100;
        bool grids = false;
        Command(body, "Apply and save MIDI rehearsal map", () =>
        {
            int ch = int.Parse(midiChannel.Text);
            int vel = int.Parse(velocity.Text);
            _ = new SteamMidi(midiMap.Text, ch, vel);
            StudioData.SaveAt(PathFor("joyride-midi.json"), new Dictionary<string, string>
            {
                ["map"] = midiMap.Text,
                ["channel"] = midiChannel.Text,
                ["velocity"] = velocity.Text,
                ["grid"] = noteGrid.IsChecked == true ? "1" : "0"
            });
            Silence();
            appliedMap = midiMap.Text;
            appliedChannel = ch;
            appliedVelocity = vel;
            grids = noteGrid.IsChecked == true;
            status.Text = "Map applied. Send neutral first on Rehearse.";
        });
        Command(body, "Restore suggested assignments in editor", () => midiMap.Text = SteamMidi.DefaultMap);
        Command(body, "Stop MIDI rehearsal", () => { Silence(); appliedMap = null; });
        body.Children.Add(midiLog);
        body = analog;
        var axis = new ComboBox();
        System.Windows.Automation.AutomationProperties.SetName(axis, "Calibration axis");
        body.Children.Add(axis);
        var tuning = Field("Low center high dead-zone% curve% response% invert(0/1) anti-dead%", "0 500 1000 5 100 100 0 0");
        body = simulate;
        Label("Start with an empty frame. Then enter A or LT=1000 and apply again. Use Monitor to see the result.");
        Command(body, "Quick start • show guided examples", () =>
        {
            status.Text = "1. Pick Steam Controller 2026 and use slot Pilot.\n2. Apply an empty frame, then A. Clear the frame to release.\n3. Apply LT=1000 for Boost. Inspect Monitor.\n4. Load named macros in the designer to link Play and Max. Actions remain silent.";
        });
        var frame = Field("Complete simulated frame • space-separated names or axis=value (0–1000)", "");
        body = analog;
        var route = Field("Preview • MIDI channel CC OSC-address feedback% (0 disables)", "1 7 /joyride/level 0");
        var midi = Field("Preview MIDI destination name", "Rehearsal");
        var port = Field("Preview loopback OSC port", "8000");
        var history = new Queue<string>();
        body = actions;
        var context = Field("Application preset • enter a process name for rehearsal", "Desktop");
        Label("Rules • Pad.A=Play, Feet.BrakeRHigh+Pad.A=Record or Pad.A>Pad.B=Save. Repeat with Pad.B=Next@250. Link actions by loading the designer macro library first.");
        var zoneAxis = Field("Zone axis • LT, StickX+, ThrottleL+ThrottleR or BrakeR-BrakeL", "LT");
        var bands = Field("Zones • calibrated 0–1000", "0-99=Idle 900-1000=Boost");
        var mappings = Field("Surface rules • unique slot names, case sensitive", "Pilot.A=Play Pilot.Zone_Boost=Max");
        var modifiers = Field("External modifiers • simulate held controls, e.g. Keys.Shift Midi.Pad1", "");
        Command(body, "Update simulated modifiers", () =>
        {
            surface.SetExternal(modifiers.Text);
            status.Text = "External holds • " + modifiers.Text;
        });
        var presets = StudioData.ReadAt<Dictionary<string, SurfacePreset>>(PathFor("joyride-surfaces.json"));
        var filter = Field("Find a named action", "");
        var navigation = new System.Windows.Controls.CheckBox { Content = "Browse with Hat0 / Hat4 and preview with Button1 or A" };
        body.Children.Add(navigation);
        var palette = new System.Windows.Controls.ListBox { Height = 84 };
        System.Windows.Automation.AutomationProperties.SetName(palette, "Action results");
        body.Children.Add(palette);
        void RefreshPalette()
        {
            palette.ItemsSource = surface.Palette.Concat(library.Keys).Distinct()
                .Where(k => k.Contains(filter.Text, StringComparison.OrdinalIgnoreCase)).Order().ToArray();
            palette.SelectedIndex = 0;
        }
        filter.TextChanged += (_, _) => RefreshPalette();
        RefreshPalette();
        string Describe(string action) => library.TryGetValue(action, out var binding)
            ? action + " • " + string.Join(", ", DescribeSteps(binding)) : action + " • unlinked";
        Command(body, "Preview selected action", () =>
        {
            if (palette.SelectedItem is string action) status.Text = Describe(action);
        });
        var follow = new System.Windows.Controls.CheckBox { Content = "Follow foreground application during monitoring" };
        void DisableFollowing() => follow.IsChecked = false;
        var undo = new Stack<SurfacePreset>();
        var redo = new Stack<SurfacePreset>();
        SurfacePreset Current() => new(zoneAxis.Text, bands.Text, mappings.Text);
        void Activate(SurfacePreset preset)
        {
            var candidate = new Surface(preset.Bands, preset.Rules);
            mix = new AxisMix(preset.Axis);
            surface = candidate;
            modifiers.Clear();
            active = preset;
            zoneAxis.Text = preset.Axis;
            bands.Text = preset.Bands;
            mappings.Text = preset.Rules;
            history.Clear();
            RefreshPalette();
            status.Text = "Surface applied. Send a baseline for each slot.";
        }
        void ApplyPreset(SurfacePreset preset)
        {
            var old = active;
            Activate(preset);
            undo.Push(old);
            redo.Clear();
        }
        Command(body, "Apply rules • manual override", () =>
        {
            DisableFollowing();
            ApplyPreset(Current());
        });
        Command(body, "Undo applied rules", () =>
        {
            DisableFollowing();
            if (undo.TryPop(out var preset)) { redo.Push(active); Activate(preset); }
        });
        Command(body, "Redo applied rules", () =>
        {
            DisableFollowing();
            if (redo.TryPop(out var preset)) { undo.Push(active); Activate(preset); }
        });
        Command(body, "Save surface under application name", () =>
        {
            var key = context.Text.Trim().ToLowerInvariant();
            if (key.Length is < 1 or > 100) throw new ArgumentException("Enter a process name.");
            ApplyPreset(Current());
            var copy = new Dictionary<string, SurfacePreset>(presets) { [key] = active };
            StudioData.SaveAt(PathFor("joyride-surfaces.json"), copy);
            presets = copy;
            status.Text = "Saved " + key;
        });
        Command(body, "Rehearse application switch • desktop fallback", () =>
        {
            if (!presets.TryGetValue(context.Text.Trim().ToLowerInvariant(), out var preset)
                && !presets.TryGetValue("desktop", out preset)) throw new ArgumentException("Save a matching preset or Desktop first.");
            ApplyPreset(preset);
        });
        Command(body, "Export applied surface…", () =>
        {
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Surface rules|*.surface.json" };
            if (file.ShowDialog(dialog) == true)
                System.IO.File.WriteAllBytes(file.FileName, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(active));
        });
        Command(body, "Import and compare surface…", () =>
        {
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "Surface rules|*.surface.json" };
            if (file.ShowDialog(dialog) != true) return;
            if (new System.IO.FileInfo(file.FileName).Length > 65536) throw new System.IO.InvalidDataException("Maximum 64 KiB.");
            var candidate = System.Text.Json.JsonSerializer.Deserialize<SurfacePreset>(System.IO.File.ReadAllBytes(file.FileName))
                ?? throw new System.IO.InvalidDataException("Expected surface settings.");
            _ = new AxisMix(candidate.Axis);
            var proposed = new Surface(candidate.Bands, candidate.Rules);
            var added = proposed.Palette.Except(surface.Palette);
            var removed = surface.Palette.Except(proposed.Palette);
            if (System.Windows.MessageBox.Show(dialog,
                $"Axis {active.Axis} → {candidate.Axis}\nZones {candidate.Bands}\nRules {candidate.Rules}\nAdded {string.Join(", ", added)}\nRemoved {string.Join(", ", removed)}",
                "Apply surface in rehearsal?", System.Windows.MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes) return;
            DisableFollowing();
            ApplyPreset(candidate);
        });
        string Diagnose()
        {
            var missing = surface.Palette.Except(library.Keys).ToArray();
            return $"{surface.Palette.Count()} actions • {decks.Count} slots • {profiles.Count} calibration sets" +
                (missing.Length > 0 ? "\nUnlinked • " + string.Join(", ", missing) : "\nAll actions linked");
        }
        Command(body, "Check current surface", () => status.Text = Diagnose());
        Command(body, "Save local diagnostic report…", () =>
        {
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Diagnostic report|*.txt" };
            if (file.ShowDialog(dialog) == true)
                System.IO.File.WriteAllText(file.FileName, Diagnose() + Environment.NewLine +
                    $"Layout {Selected().Name} • {tape.Frames.Count} recorded frames • Rehearsal only");
        });
        var exclusions = Field("Excluded process names • space separated", "");
        body.Children.Add(follow);
        string? currentApp = null;
        long nextScene = 0;
        void Follow()
        {
            if (follow.IsChecked != true || Environment.TickCount64 < nextScene) return;
            nextScene = Environment.TickCount64 + 250;
            var app = Runtime.ApplicationScene.Foreground()?.ToLowerInvariant();
            if ((app ?? "") == currentApp || app == "tappy") return;
            var excluded = app == null || exclusions.Text.Split(' ').Contains(app, StringComparer.OrdinalIgnoreCase);
            if (excluded || (!presets.TryGetValue(app!, out var chosen) && !presets.TryGetValue("desktop", out chosen)))
                Activate(new SurfacePreset("LT", "", ""));
            else Activate(chosen);
            currentApp = app ?? "";
        }
        follow.Unchecked += (_, _) => currentApp = null;
        exclusions.TextChanged += (_, _) => currentApp = null;
        body = visual;
        Label("Drag a button onto another to reorder. Save the order for this layout.");
        var order = StudioData.ReadAt<Dictionary<string, string[]>>(PathFor("joyride-order.json"));
        var alternate = new System.Windows.Controls.CheckBox { Content = "Show configured controls only" };
        body.Children.Add(alternate);
        var meters = new StackPanel();
        body.Children.Add(meters);
        var gauges = new Dictionary<string, System.Windows.Controls.ProgressBar>();
        var tiles = new Dictionary<string, TextBlock>();
        var lights = new WrapPanel();
        body.Children.Add(lights);
        void DrawDeck()
        {
            gauges.Clear();
            tiles.Clear();
            meters.Children.Clear();
            lights.Children.Clear();
            foreach (var name in Selected().Analog)
            {
                var row = new DockPanel();
                row.Children.Add(new TextBlock { Text = name, Width = 110 });
                var bar = new System.Windows.Controls.ProgressBar { Minimum = -1, Maximum = 1, Height = 12, Opacity = .25 };
                row.Children.Add(bar);
                gauges[name] = bar;
                meters.Children.Add(row);
            }
            var ordered = order.GetValueOrDefault(Selected().Name) ?? [];
            foreach (var key in ordered.Intersect(Selected().Digital).Union(Selected().Digital))
            {
                if (alternate.IsChecked == true && lookup(slot.Text.Trim() + " / " + Selected().Name)?.Bindings
                    .Any(b => b.Enabled && b.ControlId == new ControlId(key)) != true) continue;
                var tile = ToolText(key);
                tile.Margin = new System.Windows.Thickness(3);
                tile.AllowDrop = true;
                tile.Opacity = .4;
                tile.MouseMove += (_, e) =>
                {
                    if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                        System.Windows.DragDrop.DoDragDrop(tile, new System.Windows.DataObject("Tappy.Tile", key), System.Windows.DragDropEffects.Move);
                };
                tile.Drop += (_, e) =>
                {
                    if (e.Data.GetData("Tappy.Tile") is not string from || from == key || !tiles.TryGetValue(from, out var sourceTile)) return;
                    var index = lights.Children.IndexOf(tile);
                    lights.Children.Remove(sourceTile);
                    lights.Children.Insert(index, sourceTile);
                };
                tiles[key] = tile;
                lights.Children.Add(tile);
            }
        }
        alternate.Checked += (_, _) => DrawDeck();
        alternate.Unchecked += (_, _) => DrawDeck();
        Command(body, "Load local layout background for this session…", () =>
        {
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "Controller reference|*.jpg;*.jpeg;*.png" };
            if (file.ShowDialog(dialog) != true) return;
            using var stream = System.IO.File.OpenRead(file.FileName);
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 1024;
            image.StreamSource = stream;
            image.EndInit();
            lights.Background = new System.Windows.Media.ImageBrush(image) { Opacity = .35, Stretch = System.Windows.Media.Stretch.Uniform };
            lights.MinHeight = 200;
        });
        Command(body, "Clear background", () => { lights.Background = null; lights.MinHeight = 0; });
        Command(body, "Save layout order", () =>
        {
            if (alternate.IsChecked == true) throw new InvalidOperationException("Show all controls before saving.");
            order[Selected().Name] = lights.Children.Cast<TextBlock>().Select(b => b.Text).ToArray();
            StudioData.SaveAt(PathFor("joyride-order.json"), order);
        });
        selector.SelectionChanged += (_, _) => DrawDeck();
        slot.TextChanged += (_, _) => DrawDeck();
        DrawDeck();
        body = hardware;
        var assignments = StudioData.ReadAt<Dictionary<string, string>>(PathFor("joyride-assignments.json"));
        var rules = Field("Windows assignments • X=LeftX Y=LeftY Button1=A (blank for Windows joystick)", "");
        void LoadRules() => rules.Text = assignments.GetValueOrDefault(slot.Text.Trim() + " / " + Selected().Name) ?? "";
        void LoadAxis()
        {
            tuning.Text = "0 500 1000 5 100 100 0 0";
            if (axis.SelectedItem is string key && profiles.TryGetValue(slot.Text.Trim() + " / " + Selected().Name, out var map)
                && map.TryGetValue(key, out var c))
                tuning.Text = $"{c.Low} {c.Center} {c.High} {c.Dead * 100:0} {c.Curve * 100:0} {c.Response * 100:0} {(c.Invert ? 1 : 0)} {c.AntiDead * 100:0}";
        }
        void SelectDeck()
        {
            LoadRules();
            axis.ItemsSource = Selected().Analog;
            axis.SelectedIndex = 0;
            frame.Clear();
            status.Text = "Available inputs • " + string.Join(" ", Selected().Analog.Concat(Selected().Digital));
        }
        axis.SelectionChanged += (_, _) => LoadAxis();
        slot.TextChanged += (_, _) => { LoadAxis(); LoadRules(); };
        selector.SelectionChanged += (_, _) => SelectDeck();
        SelectDeck();
        body = analog;
        Calibration ParseCalibration()
        {
            var v = tuning.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            if (v.Length != 8 || v[6] is < 0 or > 1) throw new ArgumentException("Enter eight integers in the order shown.");
            var c = new Calibration(v[0], v[1], v[2], v[3] / 100d, v[4] / 100d, v[6] == 1, v[5] / 100d, v[7] / 100d);
            c.Apply(500);
            return c;
        }
        var learn = Field("Learn from an offline MIDI CC sample", "cc:1:7:64");
        Command(body, "Learn channel and controller • preview", () =>
        {
            var message = Tappy.Core.Output.MidiMessageParser.Parse(learn.Text);
            if (message.Kind != Tappy.Core.Output.MidiShortMessageKind.ControlChange) throw new ArgumentException("Supply a CC sample.");
            var fields = route.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 4) throw new ArgumentException("Set the four preview fields first.");
            route.Text = $"{message.Channel} {message.Data1} {fields[2]} {fields[3]}";
            status.Text = $"CC {message.Data1} • feedback position {message.Data2 / 127d:P0}";
        });
        var curve = new System.Windows.Shapes.Polyline
        {
            Stroke = System.Windows.Media.Brushes.Teal,
            StrokeThickness = 2,
            Width = 300,
            Height = 96
        };
        body.Children.Add(curve);
        void DrawCurve()
        {
            curve.Points.Clear();
            try
            {
                var calibration = ParseCalibration();
                for (int i = 0; i <= 100; i++)
                    curve.Points.Add(new System.Windows.Point(i * 3, 47 - 45 * calibration.Apply(i * 10)));
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException) { }
        }
        tuning.TextChanged += (_, _) => DrawCurve();
        DrawCurve();
        Command(body, "Save selected axis calibration locally", () =>
        {
            if (axis.SelectedItem is not string key) return;
            var c = ParseCalibration();
            var alias = Alias();
            var updated = new Dictionary<string, Calibration>(profiles.GetValueOrDefault(alias) ?? []) { [key] = c };
            var copy = new Dictionary<string, Dictionary<string, Calibration>>(profiles) { [alias] = updated };
            StudioData.SaveAt(PathFor("joyride.json"), copy);
            profiles = copy;
            generation++;
            ClearSlot(alias);
            decks.Remove(alias);
            status.Text = "Saved. Send a baseline frame before testing.";
        });
        void Record(string alias, Deck deck, Dictionary<string, int>? sample)
        {
            if (!recording) return;
            try { tape.Append(new(Environment.TickCount64 - start, alias.Split(" / ")[0], deck.Name, sample)); }
            catch { recording = false; throw; }
        }
        void Submit(string alias, Deck deck, Dictionary<string, int> sample, bool monitored = false, string sourceKey = "simulation", long? replayTime = null)
        {
            if (playback != null && !replayTime.HasValue) throw new InvalidOperationException("Stop replay first.");
            if (!monitored && attached.ContainsKey(alias)) throw new InvalidOperationException("Detach before replay.");
            var fields = route.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 4) throw new ArgumentException("Enter four routing fields.");
            var channel = int.Parse(fields[0]);
            var cc = int.Parse(fields[1]);
            var power = int.Parse(fields[3]);
            var destination = new CreativeRoute(midi.Text, channel, cc, fields[2], int.Parse(port.Text));
            destination.Plan(0);
            if (sources.TryGetValue(alias, out var previous) && previous != sourceKey)
            {
                Record(alias, deck, null);
                ClearSlot(alias);
                history.Clear();
            }
            var shortName = alias.Split(" / ")[0];
            if (sources.Keys.Any(k => k != alias && k.StartsWith(shortName + " / ", StringComparison.Ordinal)))
                throw new InvalidOperationException("Choose a unique rig slot or clear the previous layout.");
            sources[alias] = sourceKey;
            var bank = lookup(alias);
            if (bank != null && !engines.ContainsKey(alias)) engines.Add(alias, new BankRehearsal(alias, deck, bank));
            var changes = rig.Update(alias, deck, sample, profiles.GetValueOrDefault(alias) ?? []);
            decks[alias] = deck;
            if (deck == Deck.Steam && appliedMap != null)
            {
                if (!voices.TryGetValue(alias, out var voice))
                    voices[alias] = voice = new SteamMidi(appliedMap, appliedChannel, appliedVelocity);
                TraceMidi(alias, voice.Update(rig, alias, grids));
            }
            Record(alias, deck, sample);
            foreach (var change in changes)
            {
                if (navigation.IsChecked == true && change.Down && palette.Items.Count > 0)
                {
                    if (change.Control is "Hat0" or "Hat4")
                    {
                        var step = change.Control == "Hat0" ? -1 : 1;
                        palette.SelectedIndex = (palette.SelectedIndex + step + palette.Items.Count) % palette.Items.Count;
                        palette.ScrollIntoView(palette.SelectedItem);
                    }
                    if (change.Control is "Button1" or "A" && palette.SelectedItem is string chosen)
                    {
                        history.Enqueue("Palette • " + Describe(chosen));
                        if (history.Count > 8) history.Dequeue();
                    }
                }
                var pulse = rig.Feedback(change, Environment.TickCount64, power);
                var phase = change.Down ? "Press" : "Release";
                var result = engines.GetValueOrDefault(alias)?.Process(change);
                var actions = bank?.Bindings.Where(b => b.Enabled && b.ControlId == new ControlId(change.Control))
                    .SelectMany(DescribeSteps).Where(s => s.StartsWith(phase, StringComparison.Ordinal)) ?? [];
                history.Enqueue($"{alias} • {phase} {change.Control} {result?.Disposition} {string.Join(", ", actions)} {pulse}");
                if (history.Count > 8) history.Dequeue();
            }
            var edges = surface.Apply(shortName, deck.Controls.Where(k => rig.Active(alias, k)),
                mix.Read(rig, alias), replayTime ?? Environment.TickCount64);
            foreach (var edge in edges)
            {
                var pieces = edge.Split(" → ");
                if (pieces.Length == 2) history.Enqueue(pieces[0] + " → " + Describe(pieces[1]));
                else if (edge.Contains(".Zone_", StringComparison.Ordinal) || edge.Contains("conflicting modifiers", StringComparison.Ordinal)) history.Enqueue(edge);
                if (history.Count > 8) history.Dequeue();
            }
            if (alias == slot.Text.Trim() + " / " + Selected().Name)
            {
                foreach (var (key, tile) in tiles) tile.Opacity = rig.Active(alias, key) ? 1 : .4;
                foreach (var (key, bar) in gauges)
                {
                    var level = rig.Axis(alias, key);
                    bar.Value = level ?? 0;
                    bar.Opacity = level.HasValue ? 1 : .25;
                }
            }
            var lines = decks.Select(pair => pair.Key + " • " +
                string.Join(" ", pair.Value.Controls.Where(key => rig.Active(pair.Key, key)))).ToList();
            if (alias == slot.Text.Trim() + " / " + Selected().Name && axis.SelectedItem is string name && rig.Axis(alias, name) is double value)
            {
                var packet = Workspace.Route(value, channel, cc, fields[2]);
                var plan = destination.Plan(value);
                if (cc < 32)
                {
                    var pair = destination.HighResolution(value);
                    lines.Add($"14-bit CC {cc}/{cc + 32} • {pair.Coarse.Data2}/{pair.Fine.Data2}");
                }
                lines.Add($"{plan.Steps[0].Target} • {plan.Steps[1].Target}:{plan.Steps[1].Amount}");
                lines.Add($"{name} {value:F3} • CC {packet.Midi.Data2} • OSC {Convert.ToHexString(packet.Osc)}");
            }
            var held = watch.Observe(alias, deck.Controls.Where(key => rig.Active(alias, key)), Environment.TickCount64);
            if (held.Length > 0) lines.Add("Held at least 30 s • verify switches and axes • " + string.Join(", ", held.Take(6)));
            if (recording) lines.Add($"Recording • {tape.Frames.Count} frames");
            status.Text = string.Join(Environment.NewLine, lines.Concat(history));
        }
        body = simulate;
        Command(instrument, "Try both pads and rear buttons • simulated", () =>
        {
            if (appliedMap == null || Selected() != Deck.Steam)
                throw new InvalidOperationException("Select Steam Controller 2026 and apply the MIDI map first.");
            if (attached.Count > 0 || playback != null) throw new InvalidOperationException("Stop monitoring and replay first.");
            var alias = Alias();
            ClearSlot(alias);
            Submit(alias, Deck.Steam, [], sourceKey: "demo");
            var pads = new Dictionary<string, int>
            {
                ["LeftTouch"] = 1,
                ["RightTouch"] = 1,
                ["LeftPadX"] = 0,
                ["LeftPadY"] = 0,
                ["RightPadX"] = 1000,
                ["RightPadY"] = 1000,
                ["L4"] = 1,
                ["R5"] = 1
            };
            Submit(alias, Deck.Steam, pads, sourceKey: "demo");
            pads["LeftPadX"] = 1000;
            Submit(alias, Deck.Steam, pads, sourceKey: "demo");
            Submit(alias, Deck.Steam, [], sourceKey: "demo");
        });
        Command(body, "Apply simulated frame • first frame sets baseline", () =>
        {
            var sample = new Dictionary<string, int>();
            foreach (var token in frame.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split('=');
                if (parts.Length == 1 && Selected().Digital.Contains(token)) sample.Add(token, 1000);
                else if (parts.Length == 2 && Selected().Analog.Contains(parts[0]) &&
                    int.TryParse(parts[1], out var v) && v is >= 0 and <= 1000) sample.Add(parts[0], v);
                else throw new ArgumentException("Unknown control or invalid value • " + token);
            }
            Submit(Alias(), Selected(), sample);
        });
        body = reports;
        var descriptor = Field("Complete report layout • JSON (offline)", "");
        var source = Field("Replay source identifier", "");
        var hex = Field("Report bytes • hexadecimal", "");
        Command(body, "Replay complete report in selected slot", () =>
        {
            if (descriptor.Text.Length > 65536 || hex.Text.Length > 8192)
                throw new System.IO.InvalidDataException("Layout or report too large.");
            var layout = System.Text.Json.JsonSerializer.Deserialize<ReportLayout>(descriptor.Text)
                ?? throw new System.IO.InvalidDataException("Missing layout.");
            Submit(Alias(), Selected(), layout.Decode(Selected(), source.Text, Convert.FromHexString(hex.Text)), sourceKey: "report:" + descriptor.Text);
        });
        body = simulate;
        Command(body, "Clear this slot", () =>
        {
            if (playback != null) throw new InvalidOperationException("Stop replay first.");
            var alias = Alias();
            generation++;
            Record(alias, Selected(), null);
            attached.Remove(alias);
            if (attached.Count == 0) monitor.Stop();
            decks.Remove(alias);
            DrawDeck();
            status.Text = $"Cleared {ClearSlot(alias).Count} controls on {alias}";
        });
        body = hardware;
        Command(body, "Save assignments for this slot", () =>
        {
            _ = new Assignment(Selected(), rules.Text);
            var copy = new Dictionary<string, string>(assignments) { [Alias()] = rules.Text };
            StudioData.SaveAt(PathFor("joyride-assignments.json"), copy);
            assignments = copy;
            status.Text = "Saved assignments. Reattach to apply.";
        });
        var devices = new ComboBox();
        bool pending = false;
        void StopMonitor()
        {
            generation++;
            monitor.Stop();
            currentApp = null;
            DrawDeck();
            foreach (var name in attached.Keys)
            {
                if (recording && decks.TryGetValue(name, out var deck)) Record(name, deck, null);
                ClearSlot(name);
                decks.Remove(name);
            }
            attached.Clear();
            status.Text = "All monitored slots detached.";
        }
        void Reset()
        {
            playback?.Cancel();
            Silence();
            modifiers.Clear();
            surface.SetExternal("");
            recording = false;
            StopMonitor();
            foreach (var name in sources.Keys.ToArray()) ClearSlot(name);
            decks.Clear();
            DrawDeck();
            history.Clear();
            status.Text = "Joyride stopped. Reattach manually or start a new simulation.";
        }
        monitor.Tick += async (_, _) =>
        {
            if (pending) return;
            pending = true;
            var ticket = generation;
            var batch = attached.ToArray();
            try
            {
                var samples = await Task.Run(() => batch.Select(pair => pair.Value.Reader.Sample()).ToArray());
                if (ticket != generation) return;
                Follow();
                for (int i = 0; i < batch.Length; i++)
                {
                    var (name, source) = batch[i];
                    var sample = samples[i] ?? throw new InvalidOperationException($"Lost or changed {name}. Rediscover slots.");
                    Submit(name, source.Deck, source.Map.Translate(sample), true, "monitor");
                }
            }
            catch (Exception ex)
            {
                if (ticket != generation) return;
                Reset();
                status.Text = ex.Message;
            }
            finally { pending = false; }
        };
        dialog.Closed += (_, _) => StopMonitor();
        System.Windows.Automation.AutomationProperties.SetName(devices, "Windows joystick devices");
        body.Children.Add(devices);
        Command(body, "Discover Windows joystick slots", () =>
        {
            StopMonitor();
            devices.ItemsSource = JoyrideReader.Discover().ToArray();
            status.Text = $"{devices.Items.Count} slots. Select one for a single read. Rediscover after reconnect.";
        });
        Command(body, "Read selected slot once • generic Windows layout", () =>
        {
            if (devices.SelectedItem is not JoyrideReader reader) return;
            StopMonitor();
            var sample = reader.Sample() ?? throw new InvalidOperationException("Device unavailable. Rediscover slots.");
            selector.SelectedItem = Deck.Windows;
            slot.Text = $"Win-{reader.Slot + 1}";
            frame.Text = string.Join(" ", sample.Select(pair => pair.Key.Length == 1 ? $"{pair.Key}={pair.Value}" : pair.Key));
            Submit(Alias(), Selected(), sample, sourceKey: "snapshot:" + reader.Slot);
        });
        Command(body, "Monitor selected Windows device in this slot • preview only", () =>
        {
            if (devices.SelectedItem is not JoyrideReader reader) throw new InvalidOperationException("Discover and select a device.");
            var name = Alias();
            if (playback != null) throw new InvalidOperationException("Stop replay first.");
            var map = new Assignment(Selected(), rules.Text);
            if (attached.Values.Any(v => v.Reader.Slot == reader.Slot) || attached.ContainsKey(name))
                throw new InvalidOperationException("Device or slot in use. Detach before reassigning.");
            ClearSlot(name);
            generation++;
            attached.Add(name, (reader, Selected(), map));
            monitor.Start();
        });
        Command(body, "Stop monitoring and detach all devices", StopMonitor);
        body = tapes;
        Label("Recording • normalized controller inputs and slot names only. Clear a slot to record a disconnect.");
        var speed = new ComboBox { ItemsSource = new[] { 0.25, 0.5, 1.0, 2.0, 4.0 }, SelectedIndex = 2 };
        System.Windows.Automation.AutomationProperties.SetName(speed, "Recording playback speed");
        body.Children.Add(speed);
        Command(body, "Start fresh recording • replaces in-memory tape", () =>
        {
            if (playback != null) throw new InvalidOperationException("Stop replay first.");
            if (tape.Frames.Count > 0 && System.Windows.MessageBox.Show(dialog, "Replace this recording?",
                "New tape", System.Windows.MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes) return;
            tape = new Recording();
            start = Environment.TickCount64;
            recording = true;
            status.Text = "Recording. Send neutral frames first.";
        });
        Command(body, "Stop recording or replay", () =>
        {
            recording = false;
            if (playback != null) Reset();
            status.Text = $"Stopped • {tape.Frames.Count} frames";
        });
        Command(body, "Save input tape locally…", () =>
        {
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Joyride input tape|*.joyride.json" };
            if (file.ShowDialog(dialog) == true) System.IO.File.WriteAllBytes(file.FileName, tape.Export());
        });
        Command(body, "Open input tape…", () =>
        {
            if (recording || playback != null) throw new InvalidOperationException("Stop recording and playback first.");
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "Joyride input tape|*.joyride.json" };
            if (file.ShowDialog(dialog) != true) return;
            if (new System.IO.FileInfo(file.FileName).Length > Recording.MaxBytes) throw new System.IO.InvalidDataException("Maximum 8 MiB.");
            tape = Recording.Read(System.IO.File.ReadAllBytes(file.FileName));
            status.Text = $"Loaded {tape.Frames.Count} frames";
        });
        async Task Replay()
        {
            if (playback != null || recording || tape.Frames.Count == 0) return;
            Reset();
            using var cancel = new CancellationTokenSource();
            playback = cancel;
            var factor = (double)speed.SelectedItem;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                int index = 0;
                foreach (var item in tape.Frames)
                {
                    var wait = (int)(item.Milliseconds / factor - clock.ElapsedMilliseconds);
                    if (wait > 0) await Task.Delay(wait, cancel.Token);
                    else if (++index % 16 == 0) await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                    cancel.Token.ThrowIfCancellationRequested();
                    var name = item.Slot + " / " + item.Layout;
                    if (item.Sample == null)
                    {
                        ClearSlot(name);
                        if (name == slot.Text.Trim() + " / " + Selected().Name) DrawDeck();
                        decks.Remove(name);
                    }
                    else Submit(name, Deck.Catalog.Single(d => d.Name == item.Layout), item.Sample, sourceKey: "tape", replayTime: item.Milliseconds);
                }
                status.Text += Environment.NewLine + "Replay complete.";
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Reset(); status.Text = ex.Message; }
            finally { Silence(); playback = null; }
        }
        Command(body, "Replay tape • detaches monitors", () => { _ = Replay(); });
        var dock = (DockPanel)dialog.Content;
        var output = new ScrollViewer
        {
            Content = status,
            Height = Math.Min(150, dialog.Height / 4),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        DockPanel.SetDock(output, Dock.Bottom);
        dock.Children.Insert(dock.Children.Count - 1, output);
        void Power(object sender, Microsoft.Win32.PowerModeChangedEventArgs args)
        {
            if (args.Mode != Microsoft.Win32.PowerModes.StatusChange)
                Dispatcher.InvokeAsync(Emergency, System.Windows.Threading.DispatcherPriority.Send);
        }
        void Session(object sender, Microsoft.Win32.SessionSwitchEventArgs args) =>
            Dispatcher.InvokeAsync(Emergency, System.Windows.Threading.DispatcherPriority.Send);
        void Emergency() { appliedMap = null; Reset(); }
        StopJoyride += Emergency;
        try
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged += Power;
            Microsoft.Win32.SystemEvents.SessionSwitch += Session;
            if (present == null) dialog.ShowDialog();
            else present(dialog);
        }
        finally
        {
            StopJoyride -= Emergency;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= Power;
            Microsoft.Win32.SystemEvents.SessionSwitch -= Session;
            Reset();
        }
    }
}
