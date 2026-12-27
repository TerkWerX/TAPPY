namespace Tappy.Core.Joyride;

public sealed class Assignment
{
    private readonly Dictionary<string, string> routes = [];

    public Assignment(Deck target, string rules)
    {
        var source = Deck.Windows;
        var used = new HashSet<string>();
        foreach (var rule in rules.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = rule.Split('=');
            if (pair.Length != 2 || !(source.Analog.Contains(pair[0]) && target.Analog.Contains(pair[1]) ||
                source.Digital.Contains(pair[0]) && target.Digital.Contains(pair[1])))
                throw new ArgumentException("Check source and target types for " + rule);
            if (!used.Add(pair[1]) || !routes.TryAdd(pair[0], pair[1]))
                throw new ArgumentException("Duplicate controller assignment " + rule);
        }
        if (routes.Count == 0)
        {
            if (target != source) throw new ArgumentException("Assign controls for this layout first.");
            foreach (var key in source.Analog.Concat(source.Digital)) routes.Add(key, key);
        }
    }

    public Dictionary<string, int> Translate(IReadOnlyDictionary<string, int> input) =>
        input.Where(pair => routes.ContainsKey(pair.Key)).ToDictionary(pair => routes[pair.Key], pair => pair.Value);
}
