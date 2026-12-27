using System.Text.Json;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.Core.Joyride;

public static class LinkedBanks
{
    private sealed record Bundle(string Format, int Version, Entry[] Slots);
    private sealed record Entry(string Alias, string Bank);

    public static byte[] Encode(IReadOnlyDictionary<string, InputLayerDefinition> banks)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Bundle("Tappy.Joyride", 1,
            banks.Select(p => new Entry(p.Key, PortableBank.Export(p.Value))).ToArray()));
        _ = Decode(bytes);
        return bytes;
    }

    public static Dictionary<string, (Deck Deck, InputLayerDefinition Bank)> Decode(byte[] bytes)
    {
        if (bytes.Length > PortableBank.MaxBytes) throw new InvalidDataException("Maximum bundle size is 16 MiB.");
        var document = JsonSerializer.Deserialize<Bundle>(bytes);
        if (document is not { Format: "Tappy.Joyride", Version: 1, Slots.Length: > 0 and <= 64 })
            throw new InvalidDataException("Expected 1–64 slots in a version 1 Joyride bundle.");
        var result = new Dictionary<string, (Deck, InputLayerDefinition)>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in document.Slots)
        {
            if (entry?.Alias == null || entry.Bank == null) throw new InvalidDataException("Incomplete slot.");
            var parts = entry.Alias.Split(" / ");
            if (parts.Length != 2 || !Surface.Name(parts[0]) || parts[0].Length > 40 || !names.Add(parts[0]))
                throw new InvalidDataException("Use unique slot names.");
            var deck = Deck.Catalog.SingleOrDefault(d => d.Name == parts[1]) ?? throw new InvalidDataException("Unknown layout.");
            var bank = PortableBank.Read(entry.Bank);
            var allowed = deck.Controls.Select(k => new ControlId(k)).ToHashSet();
            if (bank.Bindings.Any(b => !allowed.Contains(b.ControlId))) throw new InvalidDataException("Control outside layout.");
            result.Add(entry.Alias, (deck, bank));
        }
        return result;
    }
}
