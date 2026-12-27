using System.IO;
using System.Windows;
using System.Windows.Controls;
using Tappy.App.Runtime;
using Tappy.Core.Profiles;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using MessageBox = System.Windows.MessageBox;

namespace Tappy.App;

public partial class MainWindow
{
    private bool ReviewImported(Window owner, IEnumerable<Tappy.Core.Models.InputLayerDefinition> banks)
    {
        var body = new StackPanel();
        var flagged = new List<(Tappy.Core.Models.ControlBindingDefinition Binding, System.Windows.Controls.CheckBox Allow)>();
        body.Children.Add(ToolText("Only approve trusted actions. Unchecked mappings will be imported disabled. Text and command contents are private. Review on a private screen."));
        foreach (var bank in banks)
        {
            foreach (var binding in bank.Bindings.Where(b => b.Enabled))
            {
                var steps = binding.PressSequence.Steps.Concat(binding.ReleaseSequence.Steps).Where(s => s.Type is
                    Tappy.Core.Models.ControllerActionStepType.PowerShellCommand or Tappy.Core.Models.ControllerActionStepType.LaunchProgram or
                    Tappy.Core.Models.ControllerActionStepType.Osc or Tappy.Core.Models.ControllerActionStepType.Midi).ToArray();
                if (steps.Length == 0) continue;
                var allow = new System.Windows.Controls.CheckBox { Content = $"Approve {bank.Id} • {binding.ControlId.Value}" };
                body.Children.Add(allow);
                flagged.Add((binding, allow));
                foreach (var s in steps) body.Children.Add(ToolText($"{s.Type} • {s.Target} {s.Amount}\n{s.Value} {s.Arguments}\n{s.WorkingDirectory}"));
            }
        }
        if (flagged.Count == 0) return true;
        var accept = new Button { Content = "Continue to review" };
        var review = ToolWindow("Review imported actions", body, accept);
        review.Owner = owner;
        accept.Click += (_, _) => review.DialogResult = true;
        if (review.ShowDialog() != true) return false;
        foreach (var item in flagged) item.Binding.Enabled = item.Allow.IsChecked == true;
        return true;
    }

    private void BankTools_OnClick(object sender, RoutedEventArgs e)
    {
        if (_workspace?.Tabs.FirstOrDefault(t => t.ViewModel == _viewModel)?.Runtime is not DeviceAwareControllerRuntime runtime ||
            runtime.GetBankEndpoint() is not { } endpoint)
        { _viewModel.ReportStatus("Confirm a device before opening bank tools."); return; }
        var selected = _viewModel.Controls.Where(tile => tile.IsGroupSelected && tile.CanAssign)
            .Select(tile => tile.ControlId).ToArray();
        var template = _viewModel.SelectedControlId;
        foreach (var tab in _workspace.Tabs) { tab.ViewModel.IsRehearsal = true; }
        if (!_workspace.IsOutputStateConfirmedSafe)
        { _viewModel.ReportStatus("Output cleanup needs attention. Restart before editing."); return; }
        var panel = new StackPanel();
        var apply = new Button { Content = "Apply preview…", IsEnabled = false };
        var dialog = ToolWindow("Bank tools", panel, apply);
        panel.Children.Add(ToolText("All tabs stay in Rehearsal. Only matching control IDs are merged. Destination-only mappings and the layout stay in place. Review trusted files only. Banks can contain private text, commands and program launches."));
        ComboBox Picker(string caption, string selected)
        {
            panel.Children.Add(ToolText(caption));
            var picker = new ComboBox
            {
                ItemsSource = endpoint.Banks,
                DisplayMemberPath = "Label",
                SelectedValuePath = "Id",
                SelectedValue = selected,
                Margin = new Thickness(0, 0, 8, 12)
            };
            System.Windows.Automation.AutomationProperties.SetName(picker, caption);
            panel.Children.Add(picker);
            return picker;
        }
        var source = Picker("Source bank for copy or export", endpoint.ActiveLayerId);
        var destination = Picker("Destination bank", endpoint.Banks.FirstOrDefault(b => b.Id != endpoint.ActiveLayerId)?.Id ?? endpoint.ActiveLayerId);
        panel.Children.Add(ToolText($"Batch template · {_viewModel.SelectedControlLabel} · {selected.Length} group-selected controls. Select tiles on the main screen before opening this tool."));
        var buttons = new WrapPanel();
        panel.Children.Add(buttons);
        var report = ToolText("Preview a copy to compare two banks without changing them.");
        var search = new System.Windows.Controls.TextBox { Margin = new Thickness(0, 8, 8, 10) };
        System.Windows.Automation.AutomationProperties.SetName(search, "Filter comparison");
        panel.Children.Add(ToolText("Filter the preview by control ID, change or action type. Apply includes all previewed changes."));
        panel.Children.Add(search);
        panel.Children.Add(report);
        var history = new BankHistory();
        var direction = 0;
        BankPreview? preview = null;
        search.TextChanged += (_, _) =>
        {
            if (preview is null) { return; }
            report.Text = string.Join("\n", preview.Summary.Split('\n').Where((line, i) =>
                i == 0 || line.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)));
        };
        void Reset()
        {
            preview = null;
            direction = 0;
            search.Clear();
            apply.IsEnabled = false;
            report.Text = "Preview again to review the selected banks.";
        }
        source.SelectionChanged += (_, _) => Reset();
        destination.SelectionChanged += (_, _) => Reset();
        void Preview(string json) => ShowPlan(runtime.PreviewBank(endpoint, (string)destination.SelectedValue, json));
        void ShowPlan(BankPreview plan)
        {
            preview = plan;
            report.Text = preview.Summary;
            apply.IsEnabled = preview.Changes > 0;
        }
        void Command(string label, Action action)
        {
            var button = new Button { Content = label };
            buttons.Children.Add(button);
            button.Click += (_, _) =>
            {
                Reset();
                try { action(); }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
                { report.Text = error.Message; }
            };
        }
        const string filter = "Tappy bank (*.tappy-bank.json)|*.tappy-bank.json";
        Command("Compare / copy", () => Preview(runtime.ExportBank(endpoint, (string)source.SelectedValue)));
        Command("Import…", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = filter };
            if (picker.ShowDialog(dialog) != true) { return; }
            if (new FileInfo(picker.FileName).Length > PortableBank.MaxBytes) { throw new InvalidDataException("Bank exceeds 16 MiB."); }
            var imported = PortableBank.Read(File.ReadAllText(picker.FileName));
            if (ReviewImported(dialog, [imported])) Preview(PortableBank.Export(imported));
        });
        Command("Export…", () =>
        {
            var picker = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = "Bank.tappy-bank.json" };
            if (picker.ShowDialog(dialog) != true) { return; }
            var json = runtime.ExportBank(endpoint, (string)source.SelectedValue);
            var temp = picker.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json);
                File.Move(temp, picker.FileName, overwrite: true);
                report.Text = "Exported " + Path.GetFileName(picker.FileName);
            }
            finally { File.Delete(temp); }
        });
        void Batch(bool clear) => ShowPlan(runtime.PreviewBatch(endpoint, (string)source.SelectedValue,
            (string)destination.SelectedValue, template, selected, clear));
        Command("Find duplicates", () => report.Text = BankHistory.Duplicates(runtime.ExportBank(endpoint, (string)destination.SelectedValue)));
        void Recall(bool undo)
        {
            ShowPlan(history.Preview((string)destination.SelectedValue, undo));
            direction = undo ? -1 : 1;
        }
        Command("Preview undo", () => Recall(true));
        Command("Preview redo", () => Recall(false));
        var apps = new ComboBox { ItemsSource = Services.ApplicationCommands.Create().Select(c => c.Category).Distinct().Order().ToArray() };
        System.Windows.Automation.AutomationProperties.SetName(apps, "Application template");
        apps.SelectionChanged += (_, _) => Reset();
        panel.Children.Insert(panel.Children.IndexOf(buttons), ToolText("Application template • first commands in catalog order on group-selected tiles. History lasts for this window."));
        panel.Children.Insert(panel.Children.IndexOf(buttons), apps);
        Command("Preview application template", () =>
        {
            var json = BankHistory.Template(apps.SelectedItem as string ?? "", selected);
            var plan = runtime.PreviewBank(endpoint, (string)destination.SelectedValue, json);
            var detail = string.Join("\n", PortableBank.Read(json).Bindings.Select(b => $"{b.ControlId.Value} → {b.Name}"));
            ShowPlan(plan with { Summary = plan.Summary + "\nRequested template\n" + detail });
        });
        Command("Preview batch copy", () => Batch(false));
        Command("Preview batch clear", () => Batch(true));
        Command("Learn controls…", () => LearnControls(runtime, endpoint, dialog));
        apply.Click += async (_, _) =>
        {
            if (preview is not { } plan || MessageBox.Show(dialog,
                $"Apply {plan.Changes} changes to {((ControllerBankChoice)destination.SelectedItem).Label}? Imported commands can run when output is enabled. Only continue with trusted mappings.",
                "Confirm bank changes", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            { return; }
            preview = null;
            panel.IsEnabled = apply.IsEnabled = false;
            try
            {
                var result = await runtime.ApplyBankAsync(plan);
                if (result.Succeeded) history.Commit(plan, direction);
                report.Text = result.Message;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
            { report.Text = error.Message; }
            finally { panel.IsEnabled = true; }
        };
        dialog.ShowDialog();
    }

    private void LearnControls(DeviceAwareControllerRuntime runtime, ControllerBankEndpoint endpoint, Window owner)
    {
        var vm = _viewModel;
        var tracker = new ControlWalkthrough(endpoint.PersistentId);
        var panel = new StackPanel();
        panel.Children.Add(ToolText("Press and release each control on the confirmed device in Rehearsal. Windows still receives pass-through input. New controls appear automatically on learned layouts. Save to retain the layout."));
        var status = ToolText("");
        panel.Children.Add(status);
        var save = new Button { Content = "Save layout" };
        var dialog = ToolWindow("Learn controls", panel, save);
        dialog.Owner = owner;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        bool Current() => runtime.IsRehearsal && endpoint.SameConnection(runtime.GetBankEndpoint());
        void Refresh()
        {
            if (!Current())
            {
                timer.Stop();
                runtime.ControlChanged -= tracker.Observe;
                save.IsEnabled = false;
                status.Text = "Device session ended. Reopen the walkthrough after confirmation.";
                return;
            }
            status.Text = tracker.Report(vm.Controls.Where(t => t.CanAssign &&
                !t.ControlId.StartsWith("combination:", StringComparison.Ordinal)).Select(t => (t.ControlId, t.Label)));
        }
        save.Click += async (_, _) =>
        {
            if (!Current()) { Refresh(); return; }
            save.IsEnabled = false;
            try
            {
                var result = await runtime.SaveProfileAsync();
                if (dialog.IsVisible) { MessageBox.Show(dialog, result.Message, "Save layout"); }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
            { if (dialog.IsVisible) { MessageBox.Show(dialog, error.Message, "Save failed"); } }
            finally { save.IsEnabled = Current(); }
        };
        timer.Tick += (_, _) => Refresh();
        runtime.ControlChanged += tracker.Observe;
        try { timer.Start(); Refresh(); dialog.ShowDialog(); }
        finally { timer.Stop(); runtime.ControlChanged -= tracker.Observe; }
    }
}
