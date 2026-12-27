using Tappy.App.Services;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.App.Runtime;

internal sealed class BankHistory
{
    private readonly List<BankPreview> _entries = [];
    private int _position;
    internal BankPreview Preview(string destination, bool undo)
    {
        var index = undo ? _position - 1 : _position;
        if (index < 0 || index >= _entries.Count) throw new InvalidOperationException("No more changes in this window.");
        var plan = _entries[index];
        if (plan.Destination != destination) throw new InvalidOperationException("Select destination " + plan.Destination);
        return undo ? plan with { Before = plan.After, After = plan.Before, Summary = "Undo • " + plan.Summary } :
            plan with { Summary = "Redo • " + plan.Summary };
    }

    internal void Commit(BankPreview plan, int direction)
    {
        if (direction != 0) { _position += direction; return; }
        _entries.RemoveRange(_position, _entries.Count - _position);
        _entries.Add(plan);
        while (_entries.Count > 20 || _entries.Sum(p => (long)p.Before.Length + p.After.Length + p.Context.Length + p.Summary.Length) > 16_000_000)
            _entries.RemoveAt(0);
        _position = _entries.Count;
    }

    internal static string Duplicates(string json)
    {
        var groups = PortableBank.Read(json).Bindings.Where(b => b.Enabled).GroupBy(b =>
        {
            var copy = b.Clone();
            copy.ControlId = new ControlId("compare:key");
            copy.Name = "";
            return PortableBank.DescribeBinding(copy);
        }).Where(g => g.Count() > 1).Select(g => string.Join(" · ", g.Select(b => b.ControlId.Value))).ToArray();
        return groups.Length == 0 ? "No duplicate enabled assignments." :
            "Same actions on multiple controls. Review intentional duplicates.\n" + string.Join("\n", groups);
    }

    internal static string Template(string category, IEnumerable<string> selected)
    {
        var commands = ApplicationCommands.Create().Where(c => c.Category == category);
        var layer = InputLayerDefinition.Create(0);
        foreach (var (control, command) in selected.Distinct().Zip(commands))
            layer.Bindings.Add(new()
            {
                ControlId = new ControlId(control),
                Name = command.Name,
                PressAction = KeyboardActionDefinition.Tap([.. command.Keys])
            });
        if (layer.Bindings.Count == 0) throw new InvalidOperationException("Choose an application and group-select assignable controls first.");
        return PortableBank.Export(layer);
    }
}
