using System.Text.Json;
using System.Text.Json.Nodes;
using Example.Contracts;
using Xunit;

namespace Skills.Tests;

public class WireJsonTests
{
    private enum DeviceType { Unknown = 0, Scraper = 1, ShipLoader = 2, Discharger = 3 }

    [Theory]
    [InlineData(JsonSerializerDefaults.Web)]
    [InlineData(JsonSerializerDefaults.General)]
    public void PreservesWireValuesAndNormalizesTime(JsonSerializerDefaults defaults)
    {
        var options = new JsonSerializerOptions(defaults);
        WireJson.Configure(options);
        var sample = new
        {
            DeviceType = DeviceType.ShipLoader,
            Timestamp = new DateTimeOffset(2026, 12, 29, 20, 0, 0, TimeSpan.FromHours(8)),
            Position = (double?)null,
            Speed = 0,
            IsRunning = false,
            DeviceIds = Array.Empty<string>()
        };
        var expected = JsonNode.Parse("""
            {"deviceType":"ShipLoader","timestamp":"2026-12-29T12:00:00.000Z",
             "position":null,"speed":0,"isRunning":false,"deviceIds":[]}
            """);
        Assert.True(JsonNode.DeepEquals(expected, JsonSerializer.SerializeToNode(sample, options)));
        Assert.Equal(DeviceType.ShipLoader, JsonSerializer.Deserialize<DeviceType>("\"ShipLoader\"", options));
        Assert.Equal(sample.Timestamp, JsonSerializer.Deserialize<DateTimeOffset>("\"2026-12-29T12:00:00.000Z\"", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DeviceType>("2", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTimeOffset>("\"2026-12-29T12:00:00\"", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<double>("\"12.3\"", options));
    }
}
