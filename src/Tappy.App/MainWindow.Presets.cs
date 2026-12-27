using System.Windows;
using System.Windows.Controls;
using Tappy.App.Runtime;
using Tappy.App.Services;
using Tappy.App.ViewModels;
using Tappy.Core.Models;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBox = System.Windows.Controls.TextBox;

namespace Tappy.App;

public partial class MainWindow
{
    internal sealed record Destination(string Provider, string Device, string Bank, string Alias);
    internal static bool Matches(Destination target, ControllerBankEndpoint endpoint) =>
        !endpoint.RequiresSessionBinding && target.Provider == endpoint.ProviderId && target.Device == endpoint.PersistentId &&
        endpoint.Banks.Any(b => b.Id == target.Bank);

    private void WorkspacePresets(Window owner)
    {
        if (_workspace == null || _workspace.Tabs.Count == 0) throw new InvalidOperationException("Confirm controllers first.");
        var body = new StackPanel();
        var dialog = ToolWindow("Workspace presets", body);
        dialog.Owner = owner;
        var records = StudioData.Read<Dictionary<string, Destination[]>>("workspaces.json");
        var picker = new ComboBox { IsEditable = true, ItemsSource = records.Keys.ToArray() };
        body.Children.Add(ToolText("Name a preset to capture all confirmed tabs. Recall keeps every tab in Rehearsal and may synchronize device indicators. Only stable device identities are accepted."));
        body.Children.Add(picker);
        var fields = new Dictionary<ControllerTab, (ControllerBankEndpoint Endpoint, TextBox Alias)>();
        foreach (var tab in _workspace.Tabs)
        {
            if (tab.Runtime.GetBankEndpoint() is not { RequiresSessionBinding: false } endpoint)
                throw new InvalidOperationException("Every tab must have a confirmed, unambiguous device.");
            var alias = new TextBox { Text = tab.Alias, MaxLength = 60 };
            fields.Add(tab, (endpoint, alias));
            body.Children.Add(ToolText($"{endpoint.DisplayName} • {endpoint.ActiveLayerId} • optional alias"));
            body.Children.Add(alias);
        }
        Command(body, "Remove selected preset…", () =>
        {
            if (!records.ContainsKey(picker.Text) || System.Windows.MessageBox.Show(dialog, $"Remove {picker.Text} from the local preset list?",
                "Remove preset", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            records.Remove(picker.Text);
            StudioData.Save("workspaces.json", records);
            picker.ItemsSource = records.Keys.ToArray();
        });
        var status = ToolText("");
        body.Children.Add(status);
        Command(body, "Save new preset and apply aliases", () =>
        {
            var name = picker.Text.Trim();
            if (name.Length == 0 || records.ContainsKey(name)) throw new InvalidOperationException("Enter a new name.");
            var targets = fields.Select(pair =>
            {
                var original = pair.Value.Endpoint;
                if (!original.SameConnection(pair.Key.Runtime.GetBankEndpoint())) throw new InvalidOperationException("Device changed.");
                return new Destination(original.ProviderId, original.PersistentId, original.ActiveLayerId, pair.Value.Alias.Text.Trim());
            }).ToArray();
            records.Add(name, targets);
            StudioData.Save("workspaces.json", records);
            foreach (var pair in fields) pair.Key.Alias = pair.Value.Alias.Text.Trim();
            picker.ItemsSource = records.Keys.ToArray();
            picker.SelectedItem = name;
            status.Text = "Preset saved.";
        });
        Command(body, "Recall selected preset…", async () =>
        {
            var generation = _workspace.StopGeneration;
            var changes = new List<(ControllerTab Tab, ControllerBankEndpoint Start, Destination Target)>();
            var applied = new List<(ControllerTab Tab, ControllerBankEndpoint Start, Destination Target)>();
            try
            {
                if (!records.TryGetValue(picker.Text, out var targets) || targets.Length != _workspace.Tabs.Count ||
                    targets.Length != fields.Count) throw new InvalidOperationException("Choose a preset matching the connected devices.");
                foreach (var target in targets)
                {
                    var pair = fields.Single(p => Matches(target, p.Value.Endpoint));
                    if (changes.Any(c => c.Tab == pair.Key)) throw new InvalidOperationException("Duplicate target.");
                    changes.Add((pair.Key, pair.Value.Endpoint, target));
                }
                if (System.Windows.MessageBox.Show(dialog, string.Join("\n", changes.Select(c => $"{c.Start.DisplayName} → {c.Target.Bank}")),
                    "Recall in Rehearsal?", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                body.IsEnabled = false;
                foreach (var tab in _workspace.Tabs) tab.ViewModel.IsRehearsal = true;
                if (!_workspace.IsOutputStateConfirmedSafe || changes.Any(c => c.Tab.Runtime is not DeviceAwareControllerRuntime runtime ||
                    !runtime.ReadyForRecall(c.Start, c.Target.Bank))) throw new InvalidOperationException("Release all controls and reopen the preset window.");
                foreach (var change in changes)
                {
                    if (!dialog.IsVisible || generation != _workspace.StopGeneration ||
                        !((DeviceAwareControllerRuntime)change.Tab.Runtime).ReadyForRecall(change.Start, change.Target.Bank))
                        throw new InvalidOperationException("Recall interrupted.");
                    if (change.Start.ActiveLayerId == change.Target.Bank) continue;
                    applied.Add(change);
                    var result = await change.Tab.ViewModel.ChangeBankAsync(change.Start, BankControlOperation.Select, change.Target.Bank);
                    if (!result.Succeeded) throw new InvalidOperationException(result.Message);
                }
                if (!dialog.IsVisible || generation != _workspace.StopGeneration || changes.Any(c =>
                    !c.Start.SameConnection(c.Tab.Runtime.GetBankEndpoint()) || c.Tab.Runtime.GetBankEndpoint()?.ActiveLayerId != c.Target.Bank))
                    throw new InvalidOperationException("Workspace changed during recall.");
                foreach (var change in changes) change.Tab.Alias = change.Target.Alias;
                dialog.Close();
            }
            catch (Exception error)
            {
                var message = error.Message;
                foreach (var change in applied.AsEnumerable().Reverse())
                {
                    try
                    {
                        var current = change.Tab.Runtime.GetBankEndpoint();
                        if (generation != _workspace.StopGeneration || !change.Start.SameConnection(current) || current!.ActiveLayerId != change.Target.Bank ||
                            !(await change.Tab.ViewModel.ChangeBankAsync(current, BankControlOperation.Select, change.Start.ActiveLayerId)).Succeeded)
                            message += $" Check device {change.Tab.Slot}.";
                    }
                    catch (Exception) { message += $" Check device {change.Tab.Slot}."; }
                }
                status.Text = message;
                if (!dialog.IsVisible) _viewModel.ReportStatus(message);
            }
            finally { body.IsEnabled = true; }
        });
        dialog.ShowDialog();
    }
}
