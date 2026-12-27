#nullable enable
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Tappy.App.Services;
using Tappy.Core.Joyride;
using Tappy.Windows.Input;
using Tappy.Windows.Output;
using ComboBox = System.Windows.Controls.ComboBox;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBox = System.Windows.Controls.TextBox;

namespace Tappy.App;

public partial class MainWindow
{
    private void SteamUsbClick(object sender, RoutedEventArgs e)
    {
        var body = new StackPanel();
        var dialog = ToolWindow("Wired Steam Controller • MIDI", body);
        body.Children.Add(ToolText("Connect one controller directly by USB. Monitoring is read-only. Only Start live MIDI can send to the selected dedicated Tappy loopback. Windows and Steam may still respond to controls."));
        var settings = new StackPanel();
        body.Children.Add(settings);
        var ports = new ComboBox { DisplayMemberPath = "Name" };
        var mode = new ComboBox { ItemsSource = new[] { "Saved Steam MIDI map or default", "Both pads • major scale", "Both pads • minor scale" }, SelectedIndex = 0 };
        var root = new TextBox { Text = "36" };
        var motion = new CheckBox { Content = "Map gyro axes continuously" };
        var grips = new CheckBox { Content = "Include experimental grip flags" };
        var grids = new CheckBox { Content = "Enable pad note grids", IsChecked = true };
        var pressure = new CheckBox { Content = "Use pad contact for note velocity" };
        var status = ToolText("Scan USB and MIDI to begin. Leave sticks centered for the first second.");
        var details = ToolText("");
        var summary = "";
        CancellationTokenSource? running = null;
        bool closing = false;
        long generation = 0;
        void Stop()
        {
            generation++;
            running?.Cancel();
        }
        void Scan()
        {
            ports.ItemsSource = null;
            var count = SteamUsb.Count();
            var devices = WinMmMidiOutput.GetDevices(false);
            var valid = devices.Where(p => WiredMidiSession.Eligible(p.Name) &&
                devices.Count(d => string.Equals(d.Name, p.Name, StringComparison.OrdinalIgnoreCase)) == 1).ToArray();
            ports.ItemsSource = valid;
            ports.SelectedIndex = -1;
            status.Text = $"Wired controllers {count} • eligible MIDI outputs {valid.Length}";
            details.Text = valid.Length == 0 ? "For DAW use, create a dedicated MIDI loopback with a sending endpoint named Tappy or Tappy followed by a space and a label. Monitoring requires no loopback." : "Choose a dedicated output for live use.";
        }
        Command(settings, "Scan USB and MIDI", Scan);
        System.Windows.Automation.AutomationProperties.SetName(ports, "Dedicated Tappy MIDI output");
        System.Windows.Automation.AutomationProperties.SetName(mode, "Steam MIDI layout");
        System.Windows.Automation.AutomationProperties.SetName(root, "Scale root note");
        settings.Children.Add(ports);
        settings.Children.Add(mode);
        settings.Children.Add(ToolText("Scale root MIDI note • 0–72"));
        settings.Children.Add(root);
        settings.Children.Add(grids);
        settings.Children.Add(pressure);
        settings.Children.Add(motion);
        settings.Children.Add(grips);
        async Task Run(bool live)
        {
            if (running != null || closing) return;
            var ticket = generation;
            var destination = (ports.SelectedItem as WinMmMidiOutput.Device)?.Name;
            try
            {
                if (live)
                {
                    if (!WiredMidiSession.Eligible(destination)) throw new InvalidOperationException("Choose a dedicated MIDI loopback first.");
                    if (System.Windows.MessageBox.Show(dialog, $"Send MIDI only to {destination}? Use a dedicated loopback with no return route. Release all controls, then press and release A when prompted.",
                        "Enable live controller MIDI", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                }
                if (ticket != generation || closing || !dialog.IsVisible) return;
                var map = StudioData.Read<Dictionary<string, string>>("joyride-midi.json");
                var calibration = StudioData.Read<Dictionary<string, Dictionary<string, Calibration>>>("joyride.json");
                var useMotion = motion.IsChecked == true;
                var useGrips = grips.IsChecked == true;
                if (live && WinMmMidiOutput.GetDevices(false).Count(d =>
                    string.Equals(d.Name, destination, StringComparison.OrdinalIgnoreCase)) != 1)
                    throw new InvalidOperationException("MIDI endpoint changed. Scan again.");
                var performance = new WiredPerformance(mode.SelectedIndex == 0 ? map.GetValueOrDefault("map") ?? SteamMidi.DefaultMap :
                    SteamMidi.PadScale(int.Parse(root.Text), mode.SelectedIndex == 2),
                    int.Parse(map.GetValueOrDefault("channel") ?? "1"), int.Parse(map.GetValueOrDefault("velocity") ?? "100"),
                    mode.SelectedIndex != 0 || grids.IsChecked == true, calibration.GetValueOrDefault("Pilot / " + Deck.Steam.Name),
                    pressure.IsChecked == true);
                using var cancel = new CancellationTokenSource();
                running = cancel;
                settings.IsEnabled = false;
                ports.SelectedIndex = -1;
                status.Text = "Opening direct USB…";
                details.Text = summary = "";
                try
                {
                    await Task.Run(async () =>
                    {
                        var token = cancel.Token;
                        token.ThrowIfCancellationRequested();
                        await using var usb = SteamUsb.Open();
                        using var session = new WiredMidiSession(performance, live ? new WinMmMidiOutput() : null, live ? destination : null);
                        var clock = Stopwatch.StartNew();
                        long next = 0, last = 0, other = 0;
                        int queued = 0;
                        var seen = new HashSet<string>();
                        var centers = new Dictionary<string, (int Low, int High)>();
                        while (true)
                        {
                            token.ThrowIfCancellationRequested();
                            var data = await usb.ReadAsync(token).ConfigureAwait(false);
                            long now = clock.ElapsedMilliseconds;
                            if (now - last > 1000) throw new System.IO.IOException("Controller state timeout.");
                            if (data[0] != 0x42) { other++; continue; }
                            var report = Triton.Decode(data, useMotion, useGrips);
                            var prior = performance.Frames;
                            session.Accept(report, token);
                            if (performance.Frames != prior) last = now;
                            if (performance.Frames <= 250)
                            {
                                foreach (var key in new[] { "LeftX", "LeftY", "RightX", "RightY" })
                                {
                                    var v = report.Controls[key];
                                    centers[key] = centers.TryGetValue(key, out var old) ? (Math.Min(old.Low, v), Math.Max(old.High, v)) : (v, v);
                                }
                            }
                            var active = report.Controls.Keys.Except(Deck.Steam.Analog).ToArray();
                            seen.UnionWith(active);
                            if (now < next || Interlocked.Exchange(ref queued, 1) != 0) continue;
                            next = now + 125;
                            var label = $"{session.Status} • {performance.Frames * 1000 / Math.Max(1, now)} Hz • {performance.Frames} states • {performance.Missing} gaps • {performance.Duplicates} duplicates • {other} other";
                            var message = session.Latest is { } m ? $"ch {m.Channel} {m.Kind} {m.Data1} {m.Data2}" : "none";
                            var snapshot = $"Held • {string.Join(" ", active)}\nSeen • {string.Join(" ", seen.Order())}\n" +
                                $"Pressed and released • {string.Join(" ", performance.VerifiedEdges)}\n" +
                                $"Still to cycle • {string.Join(" ", Triton.Names(~performance.Cycled))}\n" +
                                $"Flags {report.Flags:X8} • MIDI {session.Messages} • last {message}\n" +
                                $"Gyro {report.GyroX} {report.GyroY} {report.GyroZ} • Accel {report.AccelX} {report.AccelY} {report.AccelZ}\n" +
                                "First 250 states • midpoint / span • " + string.Join(", ", centers.Select(p =>
                                    $"{p.Key} {(p.Value.Low + p.Value.High) / 2}/{p.Value.High - p.Value.Low}")) + "\n" +
                                string.Join("\n", performance.Ranges.Select(p => $"{p.Key} • {report.Controls.GetValueOrDefault(p.Key)} • range {p.Value.Low}–{p.Value.High}"));
                            _ = Dispatcher.InvokeAsync(() =>
                            {
                                Interlocked.Exchange(ref queued, 0);
                                if (running != cancel || cancel.IsCancellationRequested) return;
                                status.Text = label;
                                details.Text = snapshot;
                                summary = label + Environment.NewLine + snapshot;
                            });
                        }
                    });
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { status.Text = "Stopped • start manually to reconnect."; }
                finally
                {
                    running = null;
                    settings.IsEnabled = true;
                    if (closing) dialog.Close();
                }
            }
            catch (Exception ex)
            {
                status.Text = "Stopped • " + ex.Message;
                if (live) System.Windows.MessageBox.Show(this, "MIDI stopped. Verify released notes in the receiving application. " + ex.Message, "Steam USB");
            }
        }
        Command(settings, "Monitor USB • no MIDI output", () => { _ = Run(false); });
        Command(settings, "Start live MIDI…", () => { _ = Run(true); });
        Command(body, "Stop USB and release notes", Stop);
        body.Children.Add(status);
        body.Children.Add(details);
        Command(body, "Save local range and button report…", () =>
        {
            if (summary.Length == 0) throw new InvalidOperationException("Monitor the controller first.");
            var file = new Microsoft.Win32.SaveFileDialog { Filter = "Controller report|*.txt" };
            if (file.ShowDialog(dialog) == true) System.IO.File.WriteAllText(file.FileName, summary);
        });
        dialog.Closing += (_, args) =>
        {
            if (running == null) return;
            args.Cancel = true;
            closing = true;
            Stop();
        };
        void Power(object sender, Microsoft.Win32.PowerModeChangedEventArgs args)
        {
            if (args.Mode != Microsoft.Win32.PowerModes.StatusChange) Dispatcher.InvokeAsync(Stop, System.Windows.Threading.DispatcherPriority.Send);
        }
        void Session(object sender, Microsoft.Win32.SessionSwitchEventArgs args) => Dispatcher.InvokeAsync(Stop, System.Windows.Threading.DispatcherPriority.Send);
        StopJoyride += Stop;
        try
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged += Power;
            Microsoft.Win32.SystemEvents.SessionSwitch += Session;
            dialog.ShowDialog();
        }
        finally
        {
            Stop();
            StopJoyride -= Stop;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= Power;
            Microsoft.Win32.SystemEvents.SessionSwitch -= Session;
        }
    }
}
