using System.IO;
using System.Windows;
using System.Windows.Controls;
using Tappy.App.Runtime;
using Tappy.App.ViewModels;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;

namespace Tappy.App;

public partial class MainWindow
{
    private Window ToolWindow(string title, StackPanel body, params Button[] commands)
    {
        var dock = new DockPanel { Margin = new Thickness(22) };
        var header = ToolText(title, true);
        DockPanel.SetDock(header, Dock.Top);
        dock.Children.Add(header);
        var footer = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
        foreach (var command in commands) { footer.Children.Add(command); }
        var stop = new Button { Content = "Emergency stop" };
        stop.Click += (_, _) => StopAll("tool window");
        footer.Children.Add(stop);
        var close = new Button { Content = "Close", IsCancel = true };
        footer.Children.Add(close);
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(footer);
        dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var dialog = new Window
        {
            Title = $"Tappy · {title}",
            Icon = Icon,
            UseLayoutRounding = true,
            SnapsToDevicePixels = true,
            Owner = IsLoaded ? this : null,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(640, SystemParameters.WorkArea.Width),
            Height = Math.Min(620, SystemParameters.WorkArea.Height * 0.9),
            Content = dock,
            Background = Background,
            Foreground = Foreground
        };
        close.Click += (_, _) => dialog.Close();
        return dialog;
    }

    private static TextBlock ToolText(string text, bool heading = false) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = heading ? 19 : 14,
        FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal,
        Margin = new Thickness(0, heading ? 8 : 0, 10, 10)
    };

    private void ProfileHistory_OnClick(object sender, RoutedEventArgs e)
    {
        if (_workspace is null) { return; }
        var panel = new StackPanel();
        var dialog = ToolWindow("Profile history", panel);
        panel.Children.Add(ToolText("Up to 20 earlier saves per device slot stay on this PC, including text and commands. Restoring replaces the whole slot and keeps a recovery copy of current edits."));
        var tabs = new WrapPanel();
        var versions = new StackPanel();
        panel.Children.Add(tabs);
        panel.Children.Add(versions);
        async Task LoadAsync(ControllerTab tab)
        {
            if (tab.Runtime is not DeviceAwareControllerRuntime runtime) { return; }
            tabs.IsEnabled = false;
            versions.Children.Clear();
            versions.Children.Add(ToolText($"Device {tab.Slot} · Local backup and history", true));
            versions.Children.Add(ToolText("Slot backups include unsaved edits, commands and private text. Workspace gestures and other slots are separate."));
            var files = new WrapPanel();
            var save = new Button { Content = "Back up slot…" };
            var openFile = new Button { Content = "Restore backup…" };
            files.Children.Add(save);
            files.Children.Add(openFile);
            versions.Children.Add(files);
            const string filter = "Tappy slot backup (*.tappy-slot.json)|*.tappy-slot.json";
            save.Click += async (_, _) =>
            {
                var picker = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = $"Device-{tab.Slot}.tappy-slot.json" };
                if (picker.ShowDialog(dialog) != true) { return; }
                panel.IsEnabled = false;
                try
                {
                    await runtime.ExportBackupAsync(picker.FileName);
                    if (dialog.IsVisible) { MessageBox.Show(dialog, "Slot backup saved.", "Profile history"); }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
                { if (dialog.IsVisible) { MessageBox.Show(dialog, e.Message, "Backup failed"); } }
                finally { panel.IsEnabled = true; }
            };
            openFile.Click += async (_, _) =>
            {
                var picker = new Microsoft.Win32.OpenFileDialog { Filter = filter };
                if (picker.ShowDialog(dialog) != true) { return; }
                panel.IsEnabled = false;
                try
                {
                    var backup = await SlotBackup.ReadAsync(picker.FileName);
                    if (!dialog.IsVisible || MessageBox.Show(dialog,
                        $"Replace Device {tab.Slot} from {picker.SafeFileName}? {backup.BankCount} banks, {backup.AssignmentCount} assignments. Only restore trusted files. Commands may run after you identify the device and enable output.",
                        "Restore in Rehearsal", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    { return; }
                    var draft = backup.Snapshot.ToEditableProfile();
                    if (!ReviewImported(dialog, draft.Controllers.SelectMany(c => c.Layers))) return;
                    var result = await runtime.RestoreAsync(backup with { Snapshot = draft.CreateSnapshot() });
                    if (!dialog.IsVisible) { return; }
                    MessageBox.Show(dialog, result.Message, "Profile history");
                    if (result.Succeeded) { dialog.Close(); }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
                { if (dialog.IsVisible) { MessageBox.Show(dialog, e.Message, "Restore failed"); } }
                finally { panel.IsEnabled = true; }
            };
            try
            {
                var history = await runtime.HistoryAsync();
                if (history.Count == 0)
                { versions.Children.Add(ToolText("No earlier versions yet. Saving a changed profile keeps its previous version here.")); }
                foreach (var entry in history)
                {
                    var stamp = entry.SavedUtc.ToLocalTime().ToString("MMM d, yyyy · HH:mm:ss");
                    var preview = new StackPanel();
                    preview.Children.Add(ToolText(stamp, true));
                    preview.Children.Add(ToolText($"{entry.Snapshot.Controllers.Count} controllers · {entry.BankCount} banks · {entry.AssignmentCount} assignments"));
                    foreach (var device in entry.Snapshot.Controllers)
                    {
                        preview.Children.Add(ToolText($"{device.DisplayName} · {string.Join(" / ", device.Layers.Select(l => l.Bindings.Count))} mappings by bank"));
                    }
                    var restore = new Button { Content = "Restore this version…", HorizontalAlignment = HorizontalAlignment.Left };
                    restore.Click += async (_, _) =>
                    {
                        if (MessageBox.Show(dialog, $"Restore Device {tab.Slot} from {stamp}? This disarms that slot. Identify it again before using output.",
                            "Restore profile", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) { return; }
                        panel.IsEnabled = false;
                        try
                        {
                            var result = await runtime.RestoreAsync(entry);
                            if (!dialog.IsVisible) { return; }
                            MessageBox.Show(dialog, result.Message, "Profile history");
                            if (result.Succeeded) { dialog.Close(); }
                        }
                        finally { panel.IsEnabled = true; }
                    };
                    preview.Children.Add(restore);
                    var card = new Border { Child = preview, Padding = new Thickness(14, 4, 14, 6), Margin = new Thickness(0, 0, 8, 10), CornerRadius = new CornerRadius(8) };
                    card.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
                    versions.Children.Add(card);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { versions.Children.Add(ToolText("History could not be read. Check local profile permissions and try again.")); }
            finally { tabs.IsEnabled = true; }
        }
        foreach (var tab in _workspace.Tabs)
        {
            var open = new Button { Content = $"Device {tab.Slot}" };
            open.Click += async (_, _) => await LoadAsync(tab);
            tabs.Children.Add(open);
        }
        var selected = _workspace.Tabs.First(t => t.ViewModel == _viewModel);
        dialog.Loaded += async (_, _) => await LoadAsync(selected);
        dialog.ShowDialog();
    }

    private async void ClearAssignment_OnClick(object sender, RoutedEventArgs e) =>
        await _viewModel.ChangeAssignmentAsync(undo: false);

    private async void UndoClear_OnClick(object sender, RoutedEventArgs e) =>
        await _viewModel.ChangeAssignmentAsync(undo: true);

    private void RehearsalPreview_OnClick(object sender, RoutedEventArgs e)
    {
        var vm = _viewModel;
        if (_workspace?.Tabs.FirstOrDefault(t => t.ViewModel == vm)?.Runtime is not DeviceAwareControllerRuntime runtime)
        { return; }
        foreach (var tab in _workspace.Tabs) { tab.ViewModel.IsRehearsal = true; }
        if (!_workspace.IsOutputStateConfirmedSafe)
        { vm.ReportStatus("Output cleanup needs attention. Restart before previewing."); return; }
        var panel = new StackPanel();
        panel.Children.Add(ToolText("All tabs stay in Rehearsal. Press a control or combination to inspect the current match. Windows still receives pass-through keys."));
        panel.Children.Add(ToolText("Offsets show programmed waits from each trigger. Output pacing and device latency can add time."));
        var timeline = ToolText("");
        panel.Children.Add(timeline);
        var dialog = ToolWindow("Rehearsal timeline", panel);
        string? current = vm.SelectedControlId;
        void Observe(object? source, RuntimeControlUpdate update)
        {
            if (update.IsPressed && !update.IsRepeat && !update.IsSnapshot)
            { Interlocked.Exchange(ref current, update.ControlId); }
        }
        // Coalesce incoming signals. Retain only the latest control while the preview is open.
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
        string? shown = null;
        void Refresh()
        {
            var id = Volatile.Read(ref current);
            var key = $"{id}|{vm.ActiveLayerName}|{runtime.IsRehearsal}|{runtime.ReservedDevice?.SessionId}|{vm.HasActiveDeviceTab}";
            if (key == shown) { return; }
            shown = key;
            timeline.Text = runtime.RehearsalPreview(id);
        }
        timer.Tick += (_, _) => Refresh();
        runtime.ControlChanged += Observe;
        try { Refresh(); timer.Start(); dialog.ShowDialog(); }
        finally { timer.Stop(); runtime.ControlChanged -= Observe; }
    }

    private void Readiness_OnClick(object sender, RoutedEventArgs e)
    {
        if (_workspace is null) { return; }
        var panel = new StackPanel();
        panel.Children.Add(ToolText("Live status across all tabs. Opening this screen leaves active outputs running."));
        var report = ToolText("");
        panel.Children.Add(report);
        void Refresh() => report.Text = _workspace.ReadinessReport(_hotkey.IsRegistered);
        var rehearse = new Button { Content = "All to Rehearsal" };
        rehearse.Click += (_, _) =>
        {
            foreach (var tab in _workspace.Tabs) { tab.ViewModel.IsRehearsal = true; }
            Refresh();
        };
        var doctor = new Button { Content = "Run Tappy Doctor" };
        var diagnostics = ToolText("Doctor checks the installed controller data and a temporary profile using simulated output.");
        panel.Children.Insert(1, diagnostics);
        doctor.Click += async (_, _) =>
        {
            doctor.IsEnabled = false;
            diagnostics.Text = "Checking this build with an isolated profile…";
            try
            {
                var result = await Task.Run(() => ReadinessSmokeRunner.DoctorAsync(AppContext.BaseDirectory));
                diagnostics.Text = ReadinessSmokeRunner.Guidance(result);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            { diagnostics.Text = "Doctor could not complete. Check temporary folder permissions and available space."; }
            finally { doctor.IsEnabled = true; }
        };
        var dialog = ToolWindow("Device readiness", panel, doctor, rehearse);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Refresh();
        try { Refresh(); timer.Start(); dialog.ShowDialog(); }
        finally { timer.Stop(); }
    }
}
