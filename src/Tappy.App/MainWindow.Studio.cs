using System.Windows;
using System.Windows.Controls;
using Tappy.App.Runtime;
using Tappy.App.Services;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBox = System.Windows.Controls.TextBox;

namespace Tappy.App;

public partial class MainWindow
{
    private static Button Command(StackPanel panel, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new Thickness(2) };
        System.Windows.Automation.AutomationProperties.SetName(button, label);
        button.Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(button);
        button.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception ex) { System.Windows.MessageBox.Show(ex.Message, label); }
        };
        return button;
    }

    private void StudioClick(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel();
        var window = ToolWindow("Studio tools", panel);
        void Option(string name, bool current, Action<bool> setter)
        {
            var box = new System.Windows.Controls.CheckBox { Content = name, IsChecked = current };
            box.Click += (_, _) => setter(box.IsChecked == true);
            panel.Children.Add(box);
        }
        Option("Abort new sequences on focus change • all tabs", Tappy.Windows.Output.WindowsControllerActionOutput.ProtectFocus,
            value => Tappy.Windows.Output.WindowsControllerActionOutput.ProtectFocus = value);
        panel.Children.Add(ToolText("Retrigger standalone run-once sequences • all tabs. Paired or held sequences ignore overlaps unless Allow is selected."));
        var overlap = new ComboBox
        {
            ItemsSource = Enum.GetValues<Tappy.Windows.Output.WindowsControllerActionOutput.Retrigger>(),
            SelectedItem = Tappy.Windows.Output.WindowsControllerActionOutput.Policy
        };
        overlap.SelectionChanged += (_, _) =>
        {
            if (overlap.SelectedItem is Tappy.Windows.Output.WindowsControllerActionOutput.Retrigger policy)
                Tappy.Windows.Output.WindowsControllerActionOutput.Policy = policy;
        };
        panel.Children.Add(overlap);
        Command(panel, "Workspace presets and device aliases…", () => WorkspacePresets(window));
        panel.Children.Add(ToolText("Search help", true));
        var query = new TextBox();
        System.Windows.Automation.AutomationProperties.SetName(query, "Search Tappy help");
        var help = ToolText("Try bank, timing, scene, restore, MIDI, rollover or stop.");
        query.TextChanged += (_, _) => help.Text = StudioData.Help(query.Text);
        panel.Children.Add(query);
        panel.Children.Add(help);
        if (_workspace?.Tabs.FirstOrDefault(t => t.ViewModel == _viewModel)?.Runtime is DeviceAwareControllerRuntime runtime &&
            runtime.GetBankEndpoint() is { } endpoint)
        {
            if (_viewModel.SelectedControlId is { } selected)
            {
                panel.Children.Add(ToolText("Session only • require a held control before the selected mapping can run. Reconfirmation clears conditions."));
                var keys = new ComboBox
                {
                    ItemsSource = _viewModel.Controls.Where(t => t.CanAssign && t.ControlId != selected).ToArray(),
                    DisplayMemberPath = "Label",
                    SelectedValuePath = "ControlId"
                };
                panel.Children.Add(keys);
                Command(panel, "Require chosen control held", () =>
                {
                    if (keys.SelectedValue is not string other) throw new InvalidOperationException("Choose a control.");
                    _viewModel.IsRehearsal = true;
                    runtime.SetCondition(endpoint, selected, other);
                    window.Close();
                });
                Command(panel, "Remove selected mapping condition", () =>
                {
                    _viewModel.IsRehearsal = true;
                    runtime.SetCondition(endpoint, selected, null);
                    window.Close();
                });
            }
            Command(panel, "Set hold timeout for this tab…", () =>
            {
                var value = Microsoft.VisualBasic.Interaction.InputBox("Seconds before returning to Rehearsal, including toggles. 0 disables.", "Hold timeout");
                if (int.TryParse(value, out var seconds) && seconds is >= 0 and <= 86400) runtime.SetHoldLimit(seconds);
            });
            panel.Children.Add(ToolText("Foreground scene • current session", true));
            panel.Children.Add(ToolText("Enter a process name without .exe or explicitly list visible apps. Matching by name can trigger any action in the selected bank. Use trusted banks only. The rule overrides manual bank selection while matched."));
            var process = new ComboBox { IsEditable = true, Text = runtime.Scene.Current?.Executable ?? "" };
            System.Windows.Automation.AutomationProperties.SetName(process, "Foreground process name");
            panel.Children.Add(process);
            Command(panel, "List visible process names once", () =>
            {
                process.ItemsSource = ApplicationScene.VisibleApps();
                process.IsDropDownOpen = true;
            });
            Command(panel, "List registered executable names once", () =>
            {
                process.ItemsSource = ApplicationScene.InstalledNames();
                process.IsDropDownOpen = true;
            });
            Command(panel, "Review Start menu labels once", () =>
            {
                var labels = ApplicationScene.MenuLabels();
                var review = new StackPanel();
                review.Children.Add(ToolText("Shortcut labels may differ from process names. Targets are never opened."));
                review.Children.Add(ToolText(string.Join("\n", labels)));
                var menu = ToolWindow("Start menu labels", review);
                menu.Owner = window;
                menu.ShowDialog();
            });
            var bank = new ComboBox
            {
                ItemsSource = endpoint.Banks,
                DisplayMemberPath = "Label",
                SelectedValuePath = "Id",
                SelectedValue = runtime.Scene.Current?.Bank ?? endpoint.ActiveLayerId
            };
            System.Windows.Automation.AutomationProperties.SetName(bank, "Scene bank");
            panel.Children.Add(bank);
            var file = "scenes-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(endpoint.ProviderId + "/" + endpoint.PersistentId))) + ".json";
            if (runtime.Scene.Active.Count > 0)
                panel.Children.Add(ToolText("Active rules\n" + string.Join("\n", runtime.Scene.Active.Select(r => $"{r.Executable} → {r.Bank}"))));
            if (!endpoint.RequiresSessionBinding)
            {
                var saved = new ComboBox { DisplayMemberPath = "Key" };
                System.Windows.Automation.AutomationProperties.SetName(saved, "Saved scene drafts");
                panel.Children.Add(saved);
                saved.SelectionChanged += (_, _) =>
                {
                    if (saved.SelectedItem is KeyValuePair<string, string> rule)
                    {
                        process.Text = rule.Key;
                        bank.SelectedValue = rule.Value;
                    }
                };
                void Refresh() => saved.ItemsSource = StudioData.Read<Dictionary<string, string>>(file).ToArray();
                Command(panel, "List saved drafts for this device", Refresh);
                Command(panel, "Save or replace draft by process name", () =>
                {
                    if (string.IsNullOrWhiteSpace(process.Text) || bank.SelectedValue is not string id)
                        throw new InvalidOperationException("Choose a process and bank.");
                    var data = StudioData.Read<Dictionary<string, string>>(file);
                    data[process.Text.Trim().ToLowerInvariant()] = id;
                    StudioData.Save(file, data);
                    Refresh();
                });
                Command(panel, "Delete selected draft", () =>
                {
                    if (saved.SelectedItem is not KeyValuePair<string, string> rule) return;
                    var data = StudioData.Read<Dictionary<string, string>>(file);
                    data.Remove(rule.Key);
                    StudioData.Save(file, data);
                    Refresh();
                });
            }
            Command(panel, "Add or replace active rule for this session", () =>
            {
                if (!endpoint.SameConnection(runtime.GetBankEndpoint()) || string.IsNullOrWhiteSpace(process.Text) ||
                    bank.SelectedValue is not string id) throw new InvalidOperationException("Recheck connection, application and bank.");
                foreach (var tab in _workspace.Tabs) tab.ViewModel.IsRehearsal = true;
                if (!_workspace.IsOutputStateConfirmedSafe) throw new InvalidOperationException("Output cleanup needs attention.");
                runtime.Scene.Add(new(endpoint.SessionId, process.Text.Trim(), id));
                window.Close();
            });
            Command(panel, "Clear all active rules", () =>
            {
                _viewModel.IsRehearsal = true;
                runtime.Scene.Current = null;
                window.Close();
            });
        }
        else panel.Children.Add(ToolText("Confirm a device to configure a foreground scene."));
        panel.Children.Add(ToolText("Display and diagnostics", true));
        Command(panel, "Simulate joystick, MIDI clock and SysEx", () =>
        {
            var lab = new StackPanel();
            var view = ToolWindow("Trigger simulator • no output", lab);
            view.Owner = window;
            lab.Children.Add(ToolText("Use pickup 64,20,60,67,80 to simulate soft takeover. One line per axis series, transport byte stream or complete SysEx frame. Use axis minimum,maximum,samples. Clock advances 24 ticks per quarter."));
            var input = new TextBox
            {
                AcceptsReturn = true,
                Height = 100,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Text = "axis -100,100,0,75,60,0,-90,0\nFA F8 F8 FC\nF0 7D 01 F7"
            };
            System.Windows.Automation.AutomationProperties.SetName(input, "Synthetic trigger data");
            lab.Children.Add(input);
            var result = ToolText("");
            Command(lab, "Simulate events", () =>
            {
                result.Text = "";
                result.Text = TriggerSimulator.Preview(input.Text);
            });
            lab.Children.Add(result);
            view.ShowDialog();
        });
        Command(panel, "Preview calibrated MIDI values", () =>
        {
            var samples = new StackPanel();
            var view = ToolWindow("Analog to MIDI • no output", samples);
            view.Owner = window;
            var status = ToolText("");
            samples.Children.Add(status);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) =>
            {
                var values = _viewModel.Controls.Where(t => t.HasAnalogValue).Take(64)
                    .Select(t => $"{t.Label} • {t.AnalogRawValue} → CC value {StudioData.Scale((int)Math.Round(t.AnalogPosition * 10000), 0, 10000)}");
                status.Text = string.Join("\n", values.DefaultIfEmpty("No analog samples on this tab."));
            };
            try { timer.Start(); view.ShowDialog(); }
            finally { timer.Stop(); }
        });
        Command(panel, "Hold selected unassigned tile to show map", () =>
        {
            var tile = _viewModel.Controls.FirstOrDefault(c => c.ControlId == _viewModel.SelectedControlId);
            if (tile == null || tile.Action != "Unassigned" || !_viewModel.IsRehearsal)
                throw new InvalidOperationException("Select an unassigned tile in Rehearsal. Windows still receives its ordinary input.");
            window.Close();
            EnableHeldMap(tile);
        });
        Command(panel, "Disable held map", StopHeldMap);
        Command(panel, "Open live rollover overlay", () => { window.Close(); OpenOverlay(); });
        var start = new System.Windows.Controls.CheckBox { Content = "Start minimized on next launch", Margin = new Thickness(8) };
        try { start.IsChecked = StudioData.Read<bool>("minimized.json"); }
        catch (Exception) { start.IsChecked = false; }
        start.Click += (_, _) =>
        {
            try { StudioData.Save("minimized.json", start.IsChecked == true); }
            catch (Exception ex) { start.IsChecked = false; System.Windows.MessageBox.Show(ex.Message); }
        };
        panel.Children.Add(start);
        Command(panel, "Manage launch at Windows sign-in…", () =>
        {
            var shortcut = SignInShortcut.ForCurrentUser();
            var enabled = shortcut.Enabled();
            var prompt = enabled ? "Remove this Tappy shortcut from your personal Startup folder?" :
                "Launch Tappy at each Windows sign-in for this user? This creates a shortcut in your personal Startup folder. Keep this installation in place.";
            if (System.Windows.MessageBox.Show(window, $"{prompt}\n\n{Environment.ProcessPath}", "Windows sign-in",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            shortcut.Set(!enabled);
            System.Windows.MessageBox.Show(window, enabled ? "Startup shortcut removed." : "Startup shortcut created.");
        });
        Command(panel, "Arrange selected tiles in a row", () => ArrangeSelection(true));
        Command(panel, "Arrange selected tiles in a column", () => ArrangeSelection(false));
        panel.Children.Add(ToolText("Hardware preparation", true));
        Command(panel, "Verify and cache signed label pack…", () =>
        {
            var pick = new Microsoft.Win32.OpenFileDialog { Filter = "Controller pack|*.tappy-controller-pack.zip" };
            if (pick.ShowDialog(window) == true)
            {
                var pack = HardwareLab.Install(pick.FileName);
                System.Windows.MessageBox.Show(window, $"{pack.Model} • {pack.Labels.Length} labels cached. No layout activated.");
            }
        });
        Command(panel, "Review cached label packs", () =>
        {
            var list = new StackPanel();
            foreach (var item in HardwareLab.Catalog())
            {
                list.Children.Add(ToolText($"{item.Model} • {item.Labels.Length} labels", true));
                var grid = new WrapPanel();
                foreach (var label in item.Labels)
                    grid.Children.Add(new Border
                    {
                        Width = 120,
                        Padding = new Thickness(5),
                        Margin = new Thickness(3),
                        BorderThickness = new Thickness(1),
                        BorderBrush = Foreground,
                        Child = ToolText(label)
                    });
                list.Children.Add(grid);
            }
            if (list.Children.Count == 0) list.Children.Add(ToolText("No cached packs."));
            var catalog = ToolWindow("Verified label packs • first 100", list);
            catalog.Owner = window;
            catalog.ShowDialog();
        });
        Command(panel, "Compare simulated HID reports…", () =>
        {
            var input = Microsoft.VisualBasic.Interaction.InputBox("Idle and pressed reports in hex, including report ID", "HID bit learner", "0100,0101");
            if (input == "") return;
            var parts = input.Split(',');
            if (parts.Length != 2) throw new ArgumentException("Enter two comma-separated hex reports.");
            var ids = HardwareLab.Learn("simulation", Convert.FromHexString(parts[0]), Convert.FromHexString(parts[1]));
            System.Windows.MessageBox.Show(window, ids.Length == 0 ? "No changes" : string.Join("\n", ids.Take(32)), $"{ids.Length} changed bits • first 32");
        });
        window.ShowDialog();
    }

    private Action? _stopHeldMap;
    private void StopHeldMap() => _stopHeldMap?.Invoke();

    private void EnableHeldMap(ViewModels.ControlTileViewModel source)
    {
        StopHeldMap();
        var vm = _viewModel;
        var endpoint = vm.GetBankEndpoint() ?? throw new InvalidOperationException("Confirm a device first.");
        var panel = new WrapPanel();
        var view = new Window
        {
            Owner = this,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Background,
            Foreground = Foreground,
            Width = Math.Min(950, SystemParameters.WorkArea.Width),
            Height = Math.Min(600, SystemParameters.WorkArea.Height),
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        void Refresh()
        {
            if (!source.IsPressed) { view.Hide(); return; }
            if (_viewModel != vm || !vm.IsRehearsal || !endpoint.SameConnection(vm.GetBankEndpoint()) ||
                !vm.Controls.Contains(source) || source.Action != "Unassigned")
            { StopHeldMap(); return; }
            panel.Children.Clear();
            panel.Children.Add(ToolText($"Manual bank {vm.SelectedBankId} • scenes may redirect", true));
            foreach (var tile in vm.Controls.OrderBy(t => t.Y).ThenBy(t => t.X))
            {
                var text = ToolText($"{tile.Label} • {tile.Action}");
                text.Width = 170;
                panel.Children.Add(text);
            }
            view.Show();
        }
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(source.IsPressed)) Refresh();
        }
        void CheckMode(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (!vm.IsRehearsal) StopHeldMap();
        }
        void Cleanup(object? sender, EventArgs args)
        {
            source.PropertyChanged -= Changed;
            vm.PropertyChanged -= CheckMode;
            _stopHeldMap = null;
        }
        view.Closed += Cleanup;
        source.PropertyChanged += Changed;
        vm.PropertyChanged += CheckMode;
        _stopHeldMap = view.Close;
        vm.ReportStatus("Hold the selected key for the manual mapping guide. Windows still receives pass-through keys.");
    }

    private Window? _overlay;

    private void OpenOverlay()
    {
        if (_overlay != null) { _overlay.Activate(); return; }
        var panel = new StackPanel();
        var dialog = ToolWindow("Live rollover", panel);
        _overlay = dialog;
        dialog.Width = Math.Min(dialog.Width, 430);
        dialog.Height = Math.Min(dialog.Height, 330);
        dialog.Topmost = true;
        var text = ToolText("", true);
        panel.Children.Add(text);
        panel.Children.Add(ToolText("Active tab • 10 samples per second. Brief presses may be missed. No history is saved."));
        var peak = 0;
        Command(panel, "Reset peak", () => peak = 0);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            var down = _viewModel.Controls.Where(t => t.IsPressed).ToArray();
            peak = Math.Max(peak, down.Length);
            var tab = _workspace?.Tabs.FirstOrDefault(t => t.ViewModel == _viewModel);
            var route = (tab?.Runtime as DeviceAwareControllerRuntime)?.RouteLabel();
            text.Text = $"{tab?.Header} • manual {_viewModel.SelectedBankId}\n{route}\n" +
                $"{(_viewModel.IsRehearsal ? "Rehearsal" : "Live")} • {down.Length} down • peak {peak}\n" +
                string.Join(" · ", down.Take(32).Select(t => t.Label)) + (down.Length > 32 ? " …" : "");
        };
        dialog.Closed += (_, _) => { timer.Stop(); _overlay = null; };
        dialog.Show();
        timer.Start();
    }

    private async void ArrangeSelection(bool row)
    {
        var vm = _viewModel;
        try
        {
            var selected = vm.Controls.Where(t => t.IsGroupSelected).OrderBy(t => row ? t.X : t.Y).ToArray();
            if (vm.IsLayoutLocked || selected.Length < 2) throw new InvalidOperationException("Unlock the layout and select at least two tiles.");
            var x = selected.Min(t => t.X);
            var y = selected.Min(t => t.Y);
            foreach (var tile in selected)
            {
                vm.MoveControl(tile, x, y);
                if (row) x = tile.X + tile.TileWidth + 12;
                else y = tile.Y + tile.TileHeight + 12;
            }
            await vm.SaveControllerLayoutAsync();
        }
        catch (Exception ex) { vm.ReportStatus(ex.Message); }
    }

}
