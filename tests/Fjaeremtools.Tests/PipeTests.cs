using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;
using Xunit;

namespace Fjaeremtools.Tests;

public class PipeTests
{
    private static string UniqueName() => PipeNames.For(2099, Random.Shared.Next(100_000, 999_999));

    [Fact]
    public async Task Host_AnswersClient_AndIsFound()
    {
        var name = UniqueName();
        using var host = new PipeHost(name, (req, _) =>
            Task.FromResult(PipeResponse.Success(req.Id, new JsonObject { ["echo"] = req.Tool })));
        host.Start();
        await Task.Delay(200);

        Assert.Contains(PipeNames.FindLocal(), s => s.PipeName == name);

        var resp = await PipeClient.CallAsync(name, new PipeRequest { Tool = "hei" },
            TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
        Assert.True(resp.Ok);
        Assert.Equal("hei", resp.Result!["echo"]!.GetValue<string>());
    }

    [Fact]
    public async Task Host_HandlesParallelClients()
    {
        var name = UniqueName();
        using var host = new PipeHost(name, async (req, ct) =>
        {
            await Task.Delay(300, ct);
            return PipeResponse.Success(req.Id, req.Tool);
        });
        host.Start();
        await Task.Delay(200);

        var calls = Enumerable.Range(0, 3).Select(i => PipeClient.CallAsync(name,
            new PipeRequest { Tool = "t" + i }, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5)));
        var results = await Task.WhenAll(calls);
        Assert.All(results, r => Assert.True(r.Ok));
    }

    [Fact]
    public async Task Client_TimesOut_WhenRevitIsBusy()
    {
        var name = UniqueName();
        using var host = new PipeHost(name, async (req, ct) =>
        {
            await Task.Delay(5000, ct);
            return PipeResponse.Success(req.Id, null);
        });
        host.Start();
        await Task.Delay(200);

        await Assert.ThrowsAsync<RevitTimeoutException>(() => PipeClient.CallAsync(name,
            new PipeRequest { Tool = "slow" }, TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Client_FailsFast_WhenNoRevit()
    {
        await Assert.ThrowsAsync<RevitUnavailableException>(() => PipeClient.CallAsync(UniqueName(),
            new PipeRequest { Tool = "x" }, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task Host_ReturnsError_WhenHandlerThrows()
    {
        var name = UniqueName();
        using var host = new PipeHost(name, (_, _) => throw new InvalidOperationException("boom"));
        host.Start();
        await Task.Delay(200);

        var resp = await PipeClient.CallAsync(name, new PipeRequest { Tool = "x" },
            TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
        Assert.False(resp.Ok);
        Assert.Contains("boom", resp.Error);
    }
}
