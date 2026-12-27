#nullable enable
using System.Windows;
using System.Windows.Controls;
using Tappy.Core.Models;
using Tappy.App.Services;
using Tappy.Core.Profiles;
using Tappy.Core.Input;
using Tappy.Core.Output;
using TextBox = System.Windows.Controls.TextBox;
using ListBox = System.Windows.Controls.ListBox;

namespace Tappy.App;

public partial class MainWindow
{
    internal static string[] DescribeSteps(ControlBindingDefinition b)
    {
        var rows = new List<string>();
        if (!b.Enabled) rows.Add("Disabled");
        void Phase(string phase, KeyboardActionDefinition keys, ControllerActionSequenceDefinition sequence)
        {
            if (keys.Keys.Count > 0) rows.Add($"{phase} {keys.Mode} {string.Join(" + ", keys.Keys.Select(k => k.Value))}");
            foreach (var step in sequence.Steps)
            {
                var detail = step.Type switch
                {
                    ControllerActionStepType.KeyboardChord => string.Join(" + ", step.Keys.Select(k => k.Value)),
                    ControllerActionStepType.Delay => $"{step.DurationMs} ms",
                    ControllerActionStepType.Midi => "message",
                    ControllerActionStepType.Text => $"{step.Value.Length} characters",
                    _ => ""
                };
                rows.Add($"{phase} {sequence.Mode} • {step.Type} {detail}");
            }
        }
        Phase("Press", b.PressAction, b.PressSequence);
        Phase("Release", b.ReleaseAction, b.ReleaseSequence);
        return [.. rows];
    }

    internal static string PrintableMap(InputLayerDefinition bank, ControllerLayoutDefinition? layout)
    {
        var grid = layout ?? ControllerLayoutDefinition.CreateGrid(bank.Bindings.Select(b => b.ControlId));
        var html = new System.Text.StringBuilder("<!doctype html><meta charset=utf-8><title>Tappy reference</title><style>body{font:14px system-ui}section{display:flex;break-inside:avoid}article{flex:1;border:1px solid #637280;border-radius:6px;margin:3px;padding:8px;min-width:0;overflow-wrap:anywhere}small{display:block;margin-top:6px}@page{size:landscape}</style><h1>Tappy • ");
        html.Append(System.Net.WebUtility.HtmlEncode(bank.Id)).Append("</h1>");
        var tiles = grid.Rows.SelectMany(row => row.Controls).Where(t => t.ControlId != null).ToArray();
        if (tiles.Length > 0 && tiles.All(t => t.X is >= 0 and < 100000 && t.Y is >= 0 and < 100000))
        {
            static int Width(LayoutControlDefinition t) => (int)Math.Clamp(134 * t.Width, 36, 600);
            static int Height(LayoutControlDefinition t) => (int)Math.Clamp(106 * t.Height, 36, 600);
            var right = (int)tiles.Max(t => t.X!.Value + Width(t)) + 4;
            var bottom = (int)tiles.Max(t => t.Y!.Value + Height(t)) + 4;
            html.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='100%' viewBox='0 0 {right} {bottom}'>");
            foreach (var tile in tiles)
            {
                var control = tile.ControlId!.Value;
                var binding = bank.Bindings.FirstOrDefault(b => b.ControlId == control);
                var title = System.Net.WebUtility.HtmlEncode(control.Value);
                var detail = System.Net.WebUtility.HtmlEncode(binding == null ? "" : DescribeSteps(binding).FirstOrDefault());
                var width = Width(tile);
                var height = Height(tile);
                html.Append($"<svg x='{(int)tile.X!.Value}' y='{(int)tile.Y!.Value}' width='{width}' height='{height}' overflow='hidden'><rect x='1' y='1' width='{width - 2}' height='{height - 2}' rx='6' fill='#edf6f5' stroke='#306860'/><text x='5' y='15' font-size='11'>{title}</text><text x='5' y='31' font-size='12'>{detail}</text></svg>");
            }
            html.Append("</svg><h2>Complete reference</h2>");
        }
        foreach (var row in grid.Rows)
        {
            html.Append("<section>");
            foreach (var tile in row.Controls)
            {
                html.Append("<article>");
                if (tile.ControlId is { } id)
                {
                    html.Append(System.Net.WebUtility.HtmlEncode(id.Value));
                    var binding = bank.Bindings.FirstOrDefault(b => b.ControlId == id);
                    if (binding != null)
                        foreach (var line in DescribeSteps(binding))
                            html.Append("<small>").Append(System.Net.WebUtility.HtmlEncode(line)).Append("</small>");
                }
                html.Append("</article>");
            }
            html.Append("</section>");
        }
        return html.ToString();
    }

    private void DesignerClick(object sender, RoutedEventArgs e)
    {
        if (_workspace != null)
        {
            foreach (var tab in _workspace.Tabs) tab.ViewModel.IsRehearsal = true;
            if (!_workspace.IsOutputStateConfirmedSafe) return;
        }
        else _viewModel.IsRehearsal = true;
        var panel = new StackPanel();
        var window = ToolWindow("Offline designer", panel);
        panel.Children.Add(ToolText("Load trusted bank exports or profiles. Work stays in memory until exported. This preview lists stored steps only. Scenes and gestures are not applied. Windows still receives physical keys."));
        var banks = new List<(string Alias, InputLayerDefinition Bank)>();
        var layouts = new Dictionary<InputLayerDefinition, ControllerLayoutDefinition>();
        var placeholders = new HashSet<ControlBindingDefinition>();
        var entries = new Dictionary<string, (InputLayerDefinition Bank, ControlBindingDefinition Binding)>();
        var search = new TextBox();
        var list = new ListBox { Height = 155 };
        var trace = ToolText("");
        var dirty = new HashSet<InputLayerDefinition>();
        window.Closing += (_, args) =>
        {
            if (dirty.Count > 0 && System.Windows.MessageBox.Show(window, $"Discard edits in {dirty.Count} unexported banks?",
                "Offline drafts", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                args.Cancel = true;
        };
        var step = 0;
        void Refresh()
        {
            entries.Clear();
            foreach (var (alias, bank) in banks)
                foreach (var binding in bank.Bindings)
                {
                    var label = $"{alias} • {binding.ControlId.Value} • {string.Join(" / ", DescribeSteps(binding))}";
                    var query = search.Text.Trim();
                    var midi = binding.PressSequence.Steps.Concat(binding.ReleaseSequence.Steps)
                        .Where(s => s.Type == ControllerActionStepType.Midi);
                    if (label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        midi.Any(s => s.Value.Contains(query, StringComparison.OrdinalIgnoreCase))) entries[label] = (bank, binding);
                }
            list.ItemsSource = entries.Keys.ToArray();
            list.SelectedIndex = 0;
        }
        void AddTemplate(string label, ControllerLayoutDefinition layout)
        {
            var bank = InputLayerDefinition.Create(0);
            foreach (var key in layout.Rows.SelectMany(r => r.Controls).Where(c => c.ControlId.HasValue)
                .Select(c => c.ControlId!.Value).Distinct())
            {
                if (key.Value == TargusKeypadLayout.TripleZeroReference) continue;
                var blank = new ControlBindingDefinition { ControlId = key, Enabled = false };
                placeholders.Add(blank);
                bank.Bindings.Add(blank);
            }
            layouts[bank] = layout;
            banks.Add(($"Slot {banks.Count + 1} • {label}", bank));
            search.Clear();
            Refresh();
        }
        var library = new Dictionary<string, ControlBindingDefinition>();
        var joyrideBanks = new Dictionary<string, InputLayerDefinition>(StringComparer.OrdinalIgnoreCase);
        Command(panel, "Joyride • controller lab and templates", () => JoyrideLab(panel, (alias, layout) =>
        {
            if (joyrideBanks.Keys.Any(k => string.Equals(k.Split(" / ")[0], alias.Split(" / ")[0], StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("That slot already has a bank.");
            AddTemplate(alias, layout);
            joyrideBanks.Add(alias, banks.Last().Bank);
        }, alias => joyrideBanks.GetValueOrDefault(alias), (alias, deck) =>
        {
            var bank = Selected().Bank;
            if (joyrideBanks.Keys.Any(k => string.Equals(k.Split(" / ")[0], alias.Split(" / ")[0], StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Use an unused slot name.");
            var controls = deck.Controls.Select(k => new ControlId(k)).ToHashSet();
            if (!bank.Bindings.Any(b => b.Enabled) || bank.Bindings.Any(b => !controls.Contains(b.ControlId)))
                throw new InvalidOperationException("Choose a bank with enabled bindings matching this controller.");
            joyrideBanks.Add(alias, bank);
        }, library));
        Command(panel, "Export Joyride slot banks including private actions…", () =>
        {
            var snapshot = joyrideBanks.ToDictionary(p => p.Key, p =>
            {
                var bank = p.Value.Clone();
                bank.Bindings = p.Value.Bindings.Where(b => !placeholders.Contains(b)).Select(b => b.Clone()).ToList();
                return bank;
            });
            var bytes = Tappy.Core.Joyride.LinkedBanks.Encode(snapshot);
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Joyride slots|*.slots.json" };
            if (file.ShowDialog(window) != true) return;
            using var stream = new FileStream(file.FileName, FileMode.CreateNew);
            stream.Write(bytes);
            stream.Flush(true);
            foreach (var bank in joyrideBanks.Values) dirty.Remove(bank);
        });
        Command(panel, "Import Joyride slot banks for rehearsal…", () =>
        {
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "Joyride slots|*.slots.json" };
            if (file.ShowDialog(window) != true) return;
            if (new FileInfo(file.FileName).Length > PortableBank.MaxBytes) throw new InvalidDataException("Maximum 16 MiB.");
            var loaded = Tappy.Core.Joyride.LinkedBanks.Decode(File.ReadAllBytes(file.FileName));
            if (loaded.Keys.Any(alias => joyrideBanks.Keys.Any(k =>
                string.Equals(k.Split(" / ")[0], alias.Split(" / ")[0], StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("Slot already in use. Open a new designer for this bundle.");
            if (System.Windows.MessageBox.Show(window, string.Join(Environment.NewLine, loaded.Keys),
                "Import these trusted banks for rehearsal?", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            foreach (var (alias, entry) in loaded)
            {
                var grid = ControllerLayoutDefinition.CreateGrid(entry.Deck.Controls.Select(k => new ControlId(k)));
                foreach (var key in entry.Deck.Controls.Select(k => new ControlId(k)))
                {
                    if (entry.Bank.Bindings.Any(b => b.ControlId == key)) continue;
                    var blank = new ControlBindingDefinition { ControlId = key, Enabled = false };
                    placeholders.Add(blank);
                    entry.Bank.Bindings.Add(blank);
                }
                layouts[entry.Bank] = grid;
                banks.Add(($"Slot {banks.Count + 1} • {alias}", entry.Bank));
                joyrideBanks.Add(alias, entry.Bank);
            }
            search.Clear();
            Refresh();
        });
        var templates = new System.Windows.Controls.ComboBox { ItemsSource = new[] { "Fire", "APC MINI", "G13", "Targus" }, SelectedIndex = 0 };
        panel.Children.Add(templates);
        Command(panel, "Add virtual controller", () => AddTemplate((string)templates.SelectedItem, templates.SelectedIndex switch
        {
            0 => MidiControllerModelCatalog.OfflineLayout(true),
            1 => MidiControllerModelCatalog.OfflineLayout(false),
            2 => Runtime.DeviceAwareControllerRuntime.CreateLogitechG13Layout(),
            _ => TargusKeypadLayout.Create()
        }));
        Command(panel, "Add bank or saved profile…", () =>
        {
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "Tappy JSON|*.json" };
            if (file.ShowDialog(window) != true) return;
            if (new FileInfo(file.FileName).Length > PortableBank.MaxBytes) throw new InvalidDataException("Maximum file size is 16 MiB.");
            var json = File.ReadAllText(file.FileName);
            if (file.FileName.EndsWith(".tappy-bank.json", StringComparison.OrdinalIgnoreCase))
                banks.Add(($"Slot {banks.Count + 1}", PortableBank.Read(json)));
            else
            {
                var profile = new ProfileSerializer().Deserialize(json).ToEditableProfile();
                foreach (var device in profile.Controllers)
                    foreach (var bank in device.Layers)
                    {
                        layouts[bank] = device.Layout;
                        foreach (var tile in device.Layout.Rows.SelectMany(r => r.Controls))
                            if (tile.ControlId is { } id && !bank.Bindings.Any(b => b.ControlId == id))
                            {
                                var placeholder = new ControlBindingDefinition { ControlId = id, Enabled = false };
                                placeholders.Add(placeholder);
                                bank.Bindings.Add(placeholder);
                            }
                        banks.Add(($"Slot {banks.Count + 1} • {bank.Id}", bank));
                    }
            }
            Refresh();
        });
        panel.Children.Add(ToolText("Find a control, shortcut, MIDI message or step type"));
        panel.Children.Add(search);
        search.TextChanged += (_, _) => Refresh();
        panel.Children.Add(list);
        panel.Children.Add(trace);
        list.SelectionChanged += (_, _) => { step = 0; trace.Text = ""; };
        (InputLayerDefinition Bank, ControlBindingDefinition Binding) Selected() =>
            list.SelectedItem is string key ? entries[key] : throw new InvalidOperationException("Choose a control first.");
        var playback = new OfflinePlayback();
        string VirtualId()
        {
            var item = Selected();
            return $"Slot {banks.FindIndex(b => b.Bank == item.Bank) + 1} • {item.Binding.ControlId.Value}";
        }
        string? condition = null;
        var log = ToolText("");
        panel.Children.Add(ToolText("Virtual controls • select across slots to simulate holds. Sequence timings appear on release, one pass only. No output."));
        var gate = ToolText("No virtual condition");
        panel.Children.Add(gate);
        Command(panel, "Use selected control as held condition for next press", () =>
        {
            condition = VirtualId();
            gate.Text = "Next press requires " + condition;
        });
        Command(panel, "Open interactive virtual pad…", () =>
        {
            var bank = Selected().Bank;
            var layout = layouts.GetValueOrDefault(bank) ?? ControllerLayoutDefinition.CreateGrid(bank.Bindings.Select(b => b.ControlId));
            var surface = new StackPanel();
            var pad = ToolWindow("Click to press or release • no output", surface);
            pad.Owner = window;
            var slot = banks.FindIndex(b => b.Bank == bank) + 1;
            var state = ToolText("Held controls remain down when switching pads. Reset to release all.");
            surface.Children.Add(state);
            foreach (var row in layout.Rows)
            {
                var strip = new WrapPanel();
                surface.Children.Add(strip);
                foreach (var tile in row.Controls)
                {
                    var binding = bank.Bindings.FirstOrDefault(b => b.ControlId == tile.ControlId);
                    if (binding == null) continue;
                    var id = $"Slot {slot} • {binding.ControlId.Value}";
                    var key = new System.Windows.Controls.Primitives.ToggleButton
                    {
                        Content = string.IsNullOrEmpty(tile.Label) ? binding.ControlId.Value : tile.Label,
                        ToolTip = string.Join("\n", DescribeSteps(binding)),
                        Margin = new Thickness(2),
                        Padding = new Thickness(6),
                        IsChecked = playback.Down(id)
                    };
                    key.Click += (_, _) =>
                    {
                        try
                        {
                            var release = playback.Down(id);
                            playback.Toggle(id, binding, condition);
                            if (!release) { condition = null; gate.Text = "No virtual condition"; }
                            search.Clear();
                            list.SelectedItem = entries.FirstOrDefault(pair => pair.Value.Binding == binding).Key;
                            state.Text = log.Text = string.Join("\n", playback.Timeline().TakeLast(5));
                        }
                        catch (Exception ex) { state.Text = ex.Message; }
                        key.IsChecked = playback.Down(id);
                    };
                    strip.Children.Add(key);
                }
            }
            pad.ShowDialog();
        });
        Command(panel, "Press or release selected virtual control", () =>
        {
            var id = VirtualId();
            var releasing = playback.Down(id);
            playback.Toggle(id, Selected().Binding, condition);
            if (!releasing) { condition = null; gate.Text = "No virtual condition"; }
            log.Text = string.Join("\n", playback.Timeline().TakeLast(12));
        });
        Command(panel, "Advance virtual clock…", () =>
        {
            var value = Microsoft.VisualBasic.Interaction.InputBox("Milliseconds", "Advance", "100");
            if (int.TryParse(value, out var ms)) playback.Advance(ms);
            log.Text = $"Clock {playback.Now} ms";
        });
        Command(panel, "Reset virtual controls", () =>
        {
            playback = new OfflinePlayback();
            condition = null;
            log.Text = "";
            gate.Text = "No virtual condition";
        });
        panel.Children.Add(log);
        Command(panel, "Compare selected bank with confirmed device", () =>
        {
            if (_workspace?.Tabs.FirstOrDefault(tab => tab.ViewModel == _viewModel)?.Runtime is not Runtime.DeviceAwareControllerRuntime runtime ||
                runtime.GetBankEndpoint() is not { } endpoint) throw new InvalidOperationException("Confirm a device in Rehearsal first.");
            var bank = Draft();
            var preview = runtime.PreviewBank(endpoint, endpoint.ActiveLayerId, PortableBank.Export(bank));
            var summary = new StackPanel();
            summary.Children.Add(ToolText(preview.Summary));
            var dialog = ToolWindow("Reconciliation • preview only", summary);
            dialog.Owner = window;
            dialog.ShowDialog();
        });
        var breakpoint = new TextBox { ToolTip = "Pause before step number (optional)" };
        panel.Children.Add(ToolText("Pause before step number • leave empty to play through"));
        panel.Children.Add(breakpoint);
        var generation = 0;
        Command(panel, "Stop preview", () => generation++);
        Command(panel, "Play stored steps without output", async () =>
        {
            if (list.SelectedItem is not string selected) return;
            var current = entries[selected].Binding.Clone();
            if (!current.Enabled) { trace.Text = "Disabled"; return; }
            var events = DescribeSteps(current);
            var run = ++generation;
            int.TryParse(breakpoint.Text, out var stop);
            var index = 0;
            foreach (var row in events)
            {
                if (!window.IsVisible || run != generation || list.SelectedItem as string != selected) break;
                if (index + 1 == stop)
                {
                    step = index;
                    trace.Text = $"Paused before step {stop}. Use Next stored step.";
                    break;
                }
                trace.Text = $"{++index}/{events.Length} {row}";
                var parts = row.Split(' ');
                var ms = row.Contains("• Delay ") && int.TryParse(parts[^2], out var duration) ? duration : 350;
                for (var left = ms; left > 0 && run == generation && window.IsVisible; left -= 100)
                    await Task.Delay(Math.Min(left, 100));
            }
        });
        Command(panel, "Next stored step", () =>
        {
            generation++;
            var rows = DescribeSteps(Selected().Binding);
            trace.Text = rows.Length == 0 ? "Unassigned" : rows[step++ % rows.Length];
        });
        var names = new System.Windows.Controls.ComboBox { IsEditable = true };
        panel.Children.Add(ToolText("Session macro library • type a name or select a saved copy"));
        panel.Children.Add(names);
        var links = new Dictionary<(InputLayerDefinition Bank, ControlId Id), string>();
        Command(panel, "Load local macro library", () =>
        {
            var stored = StudioData.Read<Dictionary<string, string>>("macro-library.json");
            var decoded = stored.ToDictionary(x => x.Key, x => PortableBank.Read(x.Value).Bindings.Single());
            foreach (var pair in decoded) library.TryAdd(pair.Key, pair.Value);
            names.ItemsSource = library.Keys.ToArray();
        });
        Command(panel, "Save library locally including private actions…", () =>
        {
            if (System.Windows.MessageBox.Show(window, "Merge current macros into the local library? Matching names will be replaced. This includes commands and text.",
                "Save library", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var stored = StudioData.Read<Dictionary<string, string>>("macro-library.json");
            foreach (var pair in library)
            {
                var single = InputLayerDefinition.Create(0);
                single.Bindings.Add(pair.Value);
                stored[pair.Key] = PortableBank.Export(single);
            }
            StudioData.Save("macro-library.json", stored);
        });
        Command(panel, "Remember selected assignment", () =>
        {
            var name = names.Text.Trim();
            if (name.Length == 0) throw new ArgumentException("Enter a name.");
            library[name] = Selected().Binding.Clone();
            names.ItemsSource = library.Keys.ToArray();
            names.SelectedItem = name;
        });
        void Replace(ControlBindingDefinition replacement)
        {
            var (bank, old) = Selected();
            dirty.Add(bank);
            links.Remove((bank, old.ControlId));
            replacement.ControlId = old.ControlId;
            bank.Bindings[bank.Bindings.IndexOf(old)] = replacement;
            Refresh();
            list.SelectedItem = entries.FirstOrDefault(pair => pair.Value.Binding == replacement).Key;
        }
        Command(panel, "Replace with library copy", () => Replace(library[names.Text.Trim()].Clone()));
        Command(panel, "Link selected tile to library entry for this session", () =>
        {
            var (bank, binding) = Selected();
            var name = names.Text.Trim();
            Replace(library[name].Clone());
            links[(bank, binding.ControlId)] = name;
        });
        Command(panel, "Refresh linked drafts from library…", () =>
        {
            if (System.Windows.MessageBox.Show(window, $"Update {links.Count} linked controls in open drafts?", "Refresh links",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            foreach (var ((bank, id), name) in links)
            {
                dirty.Add(bank);
                var copy = library[name].Clone();
                copy.ControlId = id;
                bank.Bindings[bank.Bindings.FindIndex(b => b.ControlId == id)] = copy;
            }
            Refresh();
        });
        Command(panel, "Suggest shortcuts by app or task…", () =>
        {
            var query = Microsoft.VisualBasic.Interaction.InputBox("Application or command name", "Suggestions");
            if (string.IsNullOrWhiteSpace(query)) return;
            var results = ApplicationCommands.Create().Where(c => c.SearchText.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)).Take(30);
            var choices = new StackPanel();
            var view = ToolWindow("Replace selected mapping", choices);
            view.Owner = window;
            foreach (var suggestion in results)
                Command(choices, $"{suggestion.Category} • {suggestion.Name} • {suggestion.Shortcut}", () =>
                {
                    Replace(new() { Name = suggestion.Name, PressAction = KeyboardActionDefinition.Tap([.. suggestion.Keys]) });
                    view.Close();
                });
            if (choices.Children.Count == 0) choices.Children.Add(ToolText("No matching commands."));
            view.ShowDialog();
        });
        Command(panel, "Build replacement sequence offline…", () =>
        {
            var (bank, existing) = Selected();
            var editor = new KeyboardAssignmentWindow(existing.ControlId.Value, null, () => [])
            {
                Owner = window,
                ControlName = existing.ControlId.Value,
                BankName = bank.Id,
                Title = "Replace mapping • offline • no MIDI port enumeration"
            };
            editor.CaptureBox.IsEnabled = false;
            if (editor.ShowDialog() != true) return;
            if (editor.ActionResult is { } macro)
                Replace(new() { Name = macro.Name, PressSequence = macro.PressSequence, ReleaseSequence = macro.ReleaseSequence });
            else if (editor.Result is { } direct)
                Replace(new()
                {
                    Name = direct.Name,
                    PressAction = new() { Mode = direct.PressMode, Keys = direct.PressKeys.Select(k => new KeyboardOutputKey(k)).ToList() },
                    ReleaseAction = new() { Mode = direct.ReleaseMode, Keys = direct.ReleaseKeys.Select(k => new KeyboardOutputKey(k)).ToList() }
                });
        });
        Command(panel, "Replace with keyboard tap…", () =>
        {
            var value = Microsoft.VisualBasic.Interaction.InputBox("Example CTRL + Z", "Replace selected mapping");
            if (value == "") return;
            var keys = value.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries);
            if (keys.Length > 8 || !keys.All(KeyboardOutputCapabilities.IsSupported)) throw new ArgumentException("Check key names.");
            Replace(new() { Name = value, PressAction = KeyboardActionDefinition.Tap(keys) });
        });
        InputLayerDefinition Draft()
        {
            var source = Selected().Bank;
            var bank = source.Clone();
            bank.Bindings = source.Bindings.Where(b => !placeholders.Contains(b)).Select(b => b.Clone()).ToList();
            return bank;
        }
        Command(panel, "Export selected bank as a new file…", () =>
        {
            var json = PortableBank.Export(Draft());
            _ = PortableBank.Read(json);
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Tappy bank|*.tappy-bank.json", FileName = "draft.tappy-bank.json" };
            if (file.ShowDialog(window) != true) return;
            using (var writer = new StreamWriter(new FileStream(file.FileName, FileMode.CreateNew))) writer.Write(json);
            dirty.Remove(Selected().Bank);
        });
        Command(panel, "Review bank before export", () =>
        {
            var bank = Draft();
            var json = PortableBank.Export(bank);
            var verified = PortableBank.Read(json);
            var findings = new StackPanel();
            findings.Children.Add(ToolText($"{verified.Bindings.Count} mappings • {verified.Bindings.Count(b => b.Enabled)} enabled", true));
            findings.Children.Add(ToolText(Runtime.BankHistory.Duplicates(json)));
            foreach (var binding in verified.Bindings)
            {
                var steps = binding.PressSequence.Steps.Concat(binding.ReleaseSequence.Steps).ToArray();
                var types = steps.Select(s => s.Type).Where(kind => kind is ControllerActionStepType.LaunchProgram or
                    ControllerActionStepType.PowerShellCommand or ControllerActionStepType.Midi or ControllerActionStepType.Osc).Distinct().ToArray();
                if (types.Length != 0) findings.Children.Add(ToolText($"{binding.ControlId.Value} • review {string.Join(", ", types)}"));
                foreach (var seq in new[] { binding.PressSequence, binding.ReleaseSequence })
                {
                    var issue = SequenceLimits.Validate(seq.Mode, seq.Steps.Select(s => (s.Type, s.DurationMs, s.Value.Length)));
                    if (issue != null) findings.Children.Add(ToolText($"{binding.ControlId.Value} • {issue}"));
                }
            }
            var view = ToolWindow("Bank review • offline", findings);
            view.Owner = window;
            view.ShowDialog();
        });
        Command(panel, "Save printable controller layout…", () =>
        {
            var bank = Selected().Bank;
            var html = PrintableMap(bank, layouts.GetValueOrDefault(bank));
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Local HTML|*.html" };
            if (file.ShowDialog(window) != true) return;
            using var writer = new StreamWriter(new FileStream(file.FileName, FileMode.CreateNew));
            writer.Write(html);
        });
        Command(panel, "Save filtered reference sheet…", () =>
        {
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Text|*.txt" };
            if (file.ShowDialog(window) != true) return;
            using var writer = new StreamWriter(new FileStream(file.FileName, FileMode.CreateNew));
            foreach (var label in entries.Keys) writer.WriteLine(label);
        });
        window.ShowDialog();
    }
}
