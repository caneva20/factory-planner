using System.Text.Json;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Tests.Serialization;

public sealed class JsonSerializationTests {
    [Fact]
    public void SharedSettingsUseCamelCaseStringEnumsAndIndentedOutput() {
        var json = JsonSerialization.Serialize(new ExampleDocument {
            DisplayName = "Example",
            Mode = ExampleMode.Enabled
        });

        Assert.Contains("\n", json, StringComparison.Ordinal);

        using var document = JsonDocument.Parse(json);
        Assert.Equal("Example", document.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("Enabled", document.RootElement.GetProperty("mode").GetString());
    }

    [Fact]
    public void RequiredDeserializeRejectsNullDocuments() {
        Assert.Throws<InvalidDataException>(() =>
            JsonSerialization.Deserialize<ExampleDocument>("null")
        );
    }

    [Fact]
    public void NullableDeserializeAllowsNullDocuments() {
        Assert.Null(JsonSerialization.DeserializeOrNull<ExampleDocument>("null"));
    }

    [Fact]
    public void PascalCaseDocumentsRemainReadable() {
        var restored = JsonSerialization.Deserialize<ExampleDocument>(
            """
            {
              "DisplayName": "Example",
              "Mode": "Enabled"
            }
            """);

        Assert.Equal("Example", restored.DisplayName);
        Assert.Equal(ExampleMode.Enabled, restored.Mode);
    }

    [Fact]
    public void NonNullablePropertiesAndNumericEnumsAreRejected() {
        Assert.Throws<JsonException>(() =>
            JsonSerialization.Deserialize<ExampleDocument>(
                """
                {
                  "displayName": null,
                  "mode": "Enabled"
                }
                """)
        );

        Assert.Throws<JsonException>(() =>
            JsonSerialization.Deserialize<ExampleDocument>(
                """
                {
                  "displayName": "Example",
                  "mode": 1
                }
                """)
        );
    }

    private sealed record ExampleDocument {
        public required string DisplayName { get; init; }
        public required ExampleMode Mode { get; init; }
    }

    private enum ExampleMode {
        Disabled,
        Enabled
    }
}
