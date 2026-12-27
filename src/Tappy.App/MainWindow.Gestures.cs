using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Tappy.App.Runtime;
using Tappy.App.ViewModels;
using Tappy.Core.Execution;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;

namespace Tappy.App;

public partial class MainWindow
{
    private sealed record GestureChoice(string Label, string Id, ControllerTab? Tab = null,
        ControllerBankEndpoint? Endpoint = null, string? Physical = null)
    {
        public override string ToString() => Label;
    }

    private static GestureChoice[] GestureKeys(ControllerTab tab, bool mapped)
    {
        if (tab.Runtime is not DeviceAwareControllerRuntime runtime ||
            runtime.GetBankEndpoint() is not { RequiresSessionBinding: false } endpoint) { return []; }
        var keys = new List<GestureChoice>();
        foreach (var tile in tab.ViewModel.Controls.Where(t => t.CanAssign))
        {
            if (runtime.GestureControl(tile.ControlId, mapped) is { } id)
            { keys.Add(new($"Device {tab.Slot} · {tile.Label}", id, tab, endpoint, tile.ControlId)); }
        }
        return keys.DistinctBy(k => k.Id).ToArray();
    }

    private void Gestures_OnClick(object sender, RoutedEventArgs e)
    {
        if (_workspace is null) { return; }
        var tab = _workspace.Tabs.First(t => t.ViewModel == _viewModel);
        if (tab.Runtime is not DeviceAwareControllerRuntime runtime) { return; }
        var selected = _viewModel.SelectedControlId;
        foreach (var item in _workspace.Tabs) { item.ViewModel.IsRehearsal = true; }
        if (!_workspace.IsOutputStateConfirmedSafe)
        { _viewModel.ReportStatus("Output cleanup needs attention. Restart before editing."); return; }
        var endpoint = runtime.GetBankEndpoint();
        var source = selected is null ? null : runtime.GestureControl(selected);
        var panel = new StackPanel();
        var save = new Button { Content = "Add rule" };
        var dialog = ToolWindow("Gestures and sequences", panel, save);
        var status = ToolText(_workspace.GestureLoadError ?? "All tabs stay in Rehearsal. Rules are saved locally by device and bank, separate from profile history.");
        panel.Children.Add(status);
        var editable = endpoint is { RequiresSessionBinding: false } && source is not null;
        save.IsEnabled = editable && _workspace.GestureLoadError is null;
        panel.Children.Add(ToolText(editable
            ? $"Device {tab.Slot} · {_viewModel.SelectedControlLabel} · {_viewModel.ActiveLayerName}"
            : "Select a physical control on a confirmed device. Bank buttons, combination members and ambiguous devices are excluded.", true));
        var keys = GestureKeys(tab, false);
        var targets = GestureKeys(tab, true);
        var partners = _workspace.Tabs.Where(t => t != tab).SelectMany(t => GestureKeys(t, false)).ToArray();
        var banks = endpoint?.Banks.Where(b => b.Id != endpoint.ActiveLayerId)
            .Select(b => new GestureChoice(b.Label, b.Id)).ToArray() ?? [];
        var form = new StackPanel { Visibility = editable ? Visibility.Visible : Visibility.Collapsed };
        panel.Children.Add(form);
        static ComboBox Pick(StackPanel parent, string label, object[] choices)
        {
            parent.Children.Add(ToolText(label));
            var box = new ComboBox
            {
                ItemsSource = choices,
                SelectedIndex = choices.Length > 0 ? 0 : -1,
                Margin = new Thickness(0, 0, 10, 12),
                MinHeight = 32
            };
            AutomationProperties.SetName(box, label);
            parent.Children.Add(box);
            return box;
        }
        string[] labels = ["Tap", "Double tap", "Long press", "Toggle hold", "Momentary bank",
            "One-shot bank", "Dual role", "Cross-device · additive", "Cross-device · consuming", "Leader sequence"];
        var kindBox = Pick(form, "Trigger", labels);
        var options = new StackPanel();
        form.Children.Add(options);
        ComboBox? target = null, partner = null;
        var steps = new List<ComboBox>();
        GestureKind Kind() => (GestureKind)kindBox.SelectedIndex;
        void RenderOptions()
        {
            options.Children.Clear();
            steps.Clear();
            partner = null;
            var kind = Kind();
            var hint = kind switch
            {
                GestureKind.Tap => "Run on release. Adding Double tap defers a single tap by 250 ms.",
                GestureKind.Double => "Press again within 250 ms of release. Otherwise run Tap or the original assignment.",
                GestureKind.Long => "Fire once after 500 ms. A shorter press uses Tap or the original assignment.",
                GestureKind.Toggle => "Use a held mapping. Press once to start and again to release. Stop or Rehearsal clears it.",
                GestureKind.Momentary => "Use the bank for ordinary controls while held. Release to return.",
                GestureKind.OneShot => "Use the bank for the next ordinary control only.",
                GestureKind.DualRole => "Tap for the original assignment. Hold 200 ms or press a partner for the temporary bank.",
                GestureKind.Additive => "Overlap within 60 ms on two devices in the same mode. Keep both singles and run the chord on final release.",
                GestureKind.Consuming => "Wait up to 60 ms for overlap. A match suppresses both singles. Use two devices in the same mode.",
                _ => "Release the leader, then enter one to three steps within 750 ms. No typing history is recorded."
            };
            options.Children.Add(ToolText(hint));
            if (kind is GestureKind.Additive or GestureKind.Consuming)
            {
                partner = Pick(options, "Partner on another confirmed device", partners);
            }
            if (kind == GestureKind.Leader)
            {
                GestureChoice[] optional = [new("End sequence", ""), .. keys];
                steps.Add(Pick(options, "First step", keys));
                steps.Add(Pick(options, "Second step", optional));
                steps.Add(Pick(options, "Third step", optional));
            }
            var bank = kind is GestureKind.Momentary or GestureKind.DualRole or GestureKind.OneShot;
            target = bank ? Pick(options, "Temporary bank", banks)
                : Pick(options, "Use the assignment from this control in the current bank", targets);
            if (!bank)
            {
                if (targets.FirstOrDefault(k => k.Id == source) is { } same) { target.SelectedItem = same; }
                options.Children.Add(ToolText("Actions follow later assignment edits. Map a control first if the list is empty."));
            }
        }
        kindBox.SelectionChanged += (_, _) => RenderOptions();
        RenderOptions();
        panel.Children.Add(ToolText("Saved rules across all devices", true));
        var list = new StackPanel();
        panel.Children.Add(list);
        string Label(string device, string id) =>
            keys.Concat(partners).FirstOrDefault(k => k.Endpoint?.PersistentId == device && k.Id == id)?.Label ??
            $"Device …{device[^Math.Min(6, device.Length)..]} · {id}";
        void Refresh()
        {
            list.Children.Clear();
            if (_workspace.GestureRules.Count == 0) { list.Children.Add(ToolText("No rules saved.")); }
            foreach (var rule in _workspace.GestureRules)
            {
                var tokens = string.Join(" → ", (rule.Tokens ?? []).Select(id =>
                    Label(rule.IsChord ? rule.PartnerDevice : rule.Device, id)));
                if (rule.IsChord) { tokens = $"{rule.PartnerBank} · {tokens}"; }
                var targetLabel = rule.IsBank ? rule.Target : Label(rule.Device, rule.Target);
                list.Children.Add(ToolText($"{rule.Bank} · {Label(rule.Device, rule.Source)} · {labels[(int)rule.Kind]} {tokens} → {targetLabel}"));
                var remove = new Button { Content = "Remove rule", HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
                remove.Click += (_, _) =>
                {
                    var result = _workspace.SaveGestures(_workspace.GestureRules.Where(r => r != rule).ToArray());
                    status.Text = result.Message;
                    if (result.Succeeded) { Refresh(); }
                };
                list.Children.Add(remove);
            }
        }
        static bool Current(GestureChoice choice, bool mapped)
        {
            if (choice.Tab?.Runtime is not DeviceAwareControllerRuntime device || choice.Endpoint is null ||
                device.GetBankEndpoint() is not { } current) { return false; }
            return choice.Endpoint.SameConnection(current) && choice.Endpoint.ActiveLayerId == current.ActiveLayerId &&
                device.GestureControl(choice.Physical!, mapped) == choice.Id;
        }
        save.Click += (_, _) =>
        {
            status.BringIntoView();
            if (endpoint is null || source is null || runtime.GetBankEndpoint() is not { } current ||
                !endpoint.SameConnection(current) || endpoint.ActiveLayerId != current.ActiveLayerId ||
                runtime.GestureControl(selected!) != source)
            { status.Text = "The selected device or bank changed. Reopen this editor."; return; }
            if (target?.SelectedItem is not GestureChoice action || (action.Tab is not null && !Current(action, true)))
            { status.Text = "Choose an available assignment or bank."; return; }
            var other = partner?.SelectedItem as GestureChoice;
            if (partner is not null && (other is null || !Current(other, false)))
            { status.Text = "Choose a partner on another confirmed device."; return; }
            var tokens = new List<string>();
            foreach (var box in steps)
            {
                if (box.SelectedItem is not GestureChoice step || step.Id.Length == 0) { break; }
                if (!Current(step, false)) { status.Text = "A sequence step changed. Reopen this editor."; return; }
                tokens.Add(step.Id);
            }
            if (steps.Skip(tokens.Count).Any(box => box.SelectedIndex > 0))
            { status.Text = "Choose the sequence steps in order without gaps."; return; }
            if (other is not null) { tokens.Add(other.Id); }
            if (Kind() == GestureKind.Toggle && runtime.GestureControl(action.Physical!, true, true) is null)
            { status.Text = "Toggle needs a held or repeat-while-held mapping."; return; }
            var rule = new GestureRule(endpoint.PersistentId, endpoint.ActiveLayerId, source, Kind(), action.Id,
                other?.Endpoint?.PersistentId ?? "", other?.Endpoint?.ActiveLayerId ?? "", tokens.ToArray());
            var result = _workspace.SaveGestures([.. _workspace.GestureRules, rule]);
            status.Text = result.Message;
            if (result.Succeeded) { Refresh(); }
        };
        Refresh();
        dialog.ShowDialog();
    }
}
