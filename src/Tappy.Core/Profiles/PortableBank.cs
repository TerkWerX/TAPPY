using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;

namespace Tappy.Core.Profiles;

public static class PortableBank
{
    public const int MaxBytes = 16 * 1024 * 1024;
    private sealed record Envelope(string Format, int Version, InputLayerDefinition Bank);
    private static readonly JsonSerializerOptions Options = BankOptions();

    private static JsonSerializerOptions BankOptions()
    {
        var options = ProfileSerializer.CreateOptions();
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        return options;
    }

    public static string Export(InputLayerDefinition bank)
    {
        var json = JsonSerializer.Serialize(new Envelope("Tappy.Bank", 1, bank), Options);
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes) { throw new InvalidDataException("Bank exceeds 16 MiB."); }
        return json;
    }

    public static string DescribeBinding(ControlBindingDefinition binding) =>
        JsonSerializer.Serialize(binding, Options);

    public static InputLayerDefinition Read(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes) { throw new InvalidDataException("Bank exceeds 16 MiB."); }
        try
        {
            var file = JsonSerializer.Deserialize<Envelope>(json, Options);
            if (file is not { Format: "Tappy.Bank", Version: 1, Bank.Bindings: not null })
            { throw new InvalidDataException("Expected a version 1 Tappy bank."); }
            var ids = new HashSet<ControlId>();
            foreach (var binding in file.Bank.Bindings)
            {
                if (binding is null || binding.ControlId.IsEmpty || !ids.Add(binding.ControlId))
                { throw new InvalidDataException("Each mapping needs a distinct control ID."); }
                foreach (var action in new[] { binding.PressAction, binding.ReleaseAction })
                {
                    if (action?.Keys is null || !Enum.IsDefined(action.Mode) || action.Keys.Count > 8 ||
                        action.Keys.Any(k => !KeyboardOutputCapabilities.IsSupported(k)))
                    { throw new InvalidDataException("Invalid keyboard assignment."); }
                }
                foreach (var sequence in new[] { binding.PressSequence, binding.ReleaseSequence })
                {
                    if (sequence?.Steps is null || !Enum.IsDefined(sequence.Mode) ||
                        sequence.Steps.Count > 500 || sequence.Steps.Any(step => step?.Keys is null ||
                            !Enum.IsDefined(step.Type) || step.Keys.Count > 8 || step.DurationMs is < 1 or > 600000))
                    { throw new InvalidDataException("Invalid action sequence."); }
                }
                if (binding.ReleaseAction.Mode == KeyboardActionMode.HoldUntilRelease ||
                    binding.ReleaseSequence.Mode != ControllerActionSequenceMode.RunOnce)
                { throw new InvalidDataException("Release actions cannot hold or repeat."); }
            }
            file.Bank.Normalize(0);
            return file.Bank;
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        { throw new InvalidDataException("Invalid bank data. Check the file and version.", e); }
    }
}
