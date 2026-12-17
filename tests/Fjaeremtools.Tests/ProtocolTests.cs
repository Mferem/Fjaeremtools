using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;
using Xunit;

namespace Fjaeremtools.Tests;

public class ProtocolTests
{
    [Fact]
    public void PipeName_RoundTrips()
    {
        var name = PipeNames.For(2025, 4321);
        Assert.Equal("Fjaeremtools.Revit.2025.4321", name);
        Assert.True(PipeNames.TryParse(name, out var s));
        Assert.Equal(2025, s.RevitVersion);
        Assert.Equal(4321, s.ProcessId);
    }

    [Theory]
    [InlineData("Other.Revit.2025.1")]
    [InlineData("Fjaeremtools.Revit.2025")]
    [InlineData("Fjaeremtools.Revit.x.1")]
    [InlineData("Fjaeremtools.Revit.2025.-1")]
    public void PipeName_RejectsForeignNames(string name) => Assert.False(PipeNames.TryParse(name, out _));

    [Fact]
    public void Messages_RoundTrip()
    {
        var req = new PipeRequest { Tool = "get_revit_status", Args = new JsonObject { ["a"] = 1 } };
        var back = PipeJson.Deserialize<PipeRequest>(PipeJson.Serialize(req));
        Assert.Equal(req.Id, back.Id);
        Assert.Equal(1, back.Args!["a"]!.GetValue<int>());

        var resp = PipeResponse.Success("x", new JsonObject { ["b"] = "c" }, new Timings { QueueMs = 1, ExecuteMs = 2 });
        var json = PipeJson.Serialize(resp);
        Assert.DoesNotContain("\n", json); // én melding = én linje
        Assert.DoesNotContain("error", json);
        var r = PipeJson.Deserialize<PipeResponse>(json);
        Assert.True(r.Ok);
        Assert.Equal(2, r.Timings!.ExecuteMs);
    }

    [Fact]
    public void Units_ConvertFeetToMm()
    {
        Assert.Equal(304.8, Units.FeetToMm(1));
        Assert.Equal(1.0, Units.MmToFeet(304.8), 10);
    }

    [Fact]
    public void Catalog_NamesAreUniqueAndAnnotated()
    {
        var names = ToolCatalog.All.Select(t => t.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        foreach (var tool in ToolCatalog.All)
        {
            var mcp = tool.ToMcp();
            Assert.Equal("object", mcp["inputSchema"]!["type"]!.GetValue<string>());
            Assert.Equal(tool.ReadOnly, mcp["annotations"]!["readOnlyHint"]!.GetValue<bool>());
            Assert.True(tool.Description.Length < 400, $"{tool.Name}: beskrivelsen er lang og koster tokens.");
        }
    }
}

public class EncodingTests
{
    [Fact]
    public void NorwegianLetters_AreNotEscaped()
    {
        var json = PipeJson.Serialize(PipeResponse.Success("1", System.Text.Json.Nodes.JsonValue.Create("Bygg Æøå")));
        Assert.Contains("Bygg Æøå", json);
    }
}
