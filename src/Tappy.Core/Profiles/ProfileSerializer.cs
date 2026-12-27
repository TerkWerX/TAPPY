using System.Text.Json;
using System.Text.Json.Serialization;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;

namespace Tappy.Core.Profiles;

public sealed class ProfileSerializer
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public string Serialize(TappyProfile profile) => Serialize(profile.CreateSnapshot());

    public string Serialize(TappyProfileSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot.ToEditableProfile(), Options);
    }

    public TappyProfileSnapshot Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("The Tappy profile is empty.");
        }

        try
        {
            // Read the schema before interpreting any fields that may have changed type.
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            { throw new InvalidDataException("Expected a Tappy profile object."); }
            var versionSeen = false;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!property.Name.Equals("SchemaVersion", StringComparison.OrdinalIgnoreCase)) { continue; }
                if (versionSeen || property.Value.ValueKind != JsonValueKind.Number ||
                    !property.Value.TryGetInt32(out var version) || version < 0)
                { throw new InvalidDataException("Invalid or duplicate profile schema."); }
                if (version > TappyProfile.CurrentSchemaVersion)
                {
                    throw new InvalidDataException(
                        $"Profile schema {version} requires a newer version of Tappy. The file was left unchanged.",
                        new NotSupportedException("Future profile schema"));
                }
                versionSeen = true;
            }
            var profile = document.RootElement.Deserialize<TappyProfile>(Options)
                ?? throw new InvalidDataException("The Tappy profile is invalid.");
            ValidateCollectionEntries(profile);
            profile.Normalize();
            return profile.CreateSnapshot();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The Tappy profile is invalid JSON.", exception);
        }
        catch (ArgumentException exception)
        {
            // Model constructors also validate required identity fields. Treat
            // their rejection as corrupt profile data so recovery can proceed.
            throw new InvalidDataException("The Tappy profile contains an invalid required value.", exception);
        }
    }

    private static void ValidateCollectionEntries(TappyProfile profile)
    {
        foreach (var controller in RequireEntries(profile.Controllers, "controllers"))
        {
            foreach (var row in RequireEntries(controller.Layout?.Rows, "layout rows"))
            {
                _ = RequireEntries(row.Controls, "layout controls").ToArray();
            }

            foreach (var layer in RequireEntries(controller.Layers, "layers"))
            {
                foreach (var binding in RequireEntries(layer.Bindings, "bindings"))
                {
                    _ = RequireEntries(binding.PressSequence?.Steps, "press sequence steps").ToArray();
                    _ = RequireEntries(binding.ReleaseSequence?.Steps, "release sequence steps").ToArray();
                }
            }
        }
    }

    private static IEnumerable<T> RequireEntries<T>(IEnumerable<T>? entries, string name) where T : class
    {
        foreach (var entry in entries ?? [])
        {
            if (entry is null)
            {
                throw new InvalidDataException($"The Tappy profile contains a null entry in {name}.");
            }

            yield return entry;
        }
    }

    private static string ReadIdentifier(ref Utf8JsonReader reader) => reader.TokenType switch
    {
        JsonTokenType.String => reader.GetString() ?? string.Empty,
        JsonTokenType.Null => string.Empty,
        _ => throw new JsonException("Profile identifiers must be strings.")
    };

    internal static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new ControllerSessionIdConverter());
        options.Converters.Add(new NullableControllerPersistentIdConverter());
        options.Converters.Add(new ControlIdConverter());
        options.Converters.Add(new KeyboardOutputKeyConverter());
        return options;
    }

    private sealed class ControllerSessionIdConverter : JsonConverter<ControllerSessionId>
    {
        public override ControllerSessionId Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options) => new(ReadIdentifier(ref reader));

        public override void Write(Utf8JsonWriter writer, ControllerSessionId value,
            JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    private sealed class NullableControllerPersistentIdConverter : JsonConverter<ControllerPersistentId>
    {
        public override ControllerPersistentId Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options) => new(ReadIdentifier(ref reader));

        public override void Write(Utf8JsonWriter writer, ControllerPersistentId value,
            JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    private sealed class ControlIdConverter : JsonConverter<ControlId>
    {
        public override ControlId Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options) => new(ReadIdentifier(ref reader));

        public override void Write(Utf8JsonWriter writer, ControlId value,
            JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    private sealed class KeyboardOutputKeyConverter : JsonConverter<KeyboardOutputKey>
    {
        public override KeyboardOutputKey Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options) => new(ReadIdentifier(ref reader));

        public override void Write(Utf8JsonWriter writer, KeyboardOutputKey value,
            JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }
}
