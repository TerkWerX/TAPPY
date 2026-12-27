using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.Core.Tests;

public sealed class MigrationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void SparseLegacyBankSurvivesCanonicalRoundTrip(int schema)
    {
        var json = $$$"""
        {
          "schemaVersion": {{{schema}}},
          "rememberedReconnectPersistentId": "missing",
          "controllers": [{
            "identity": {"sessionId":"old","persistentId":"pad","confidence":"PortBound","displayName":"Pad"},
            "activeLayerId":"BANK-B",
            "layers":[{"id":"bank-a"},{"id":"bank-b","bindings":[
              {"controlId":"pad:1","pressAction":{"mode":"HoldUntilRelease","keys":["F24"]}}
            ]}]
          }]
        }
        """;
        var serializer = new ProfileSerializer();
        var snapshot = serializer.Deserialize(json);
        Assert.Equal(TappyProfile.CurrentSchemaVersion, snapshot.SchemaVersion);
        Assert.Null(snapshot.RememberedReconnectPersistentId);
        var controller = Assert.Single(snapshot.Controllers);
        Assert.Equal("bank-b", controller.ActiveLayerId);
        var binding = Assert.Single(controller.FindLayer("bank-b")!.Bindings);
        Assert.Equal("F24", Assert.Single(binding.PressAction.Keys).Value);
        Assert.Equal(KeyboardActionMode.HoldUntilRelease, binding.PressAction.Mode);
        var canonical = serializer.Serialize(snapshot);
        Assert.Equal(canonical, serializer.Serialize(serializer.Deserialize(canonical)));
    }

    [Theory]
    [InlineData("""{"SchemaVersion":-1}""")]
    [InlineData("""{"SchemaVersion":2,"schemaVersion":5}""")]
    [InlineData("""{"schemaVersion":"6"}""")]
    public void InvalidSchemaIsNotSilentlyRewritten(string json) =>
        Assert.Throws<InvalidDataException>(() => new ProfileSerializer().Deserialize(json));
}
