using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;
using Fjaeremtools.Revit.Tools;

namespace Fjaeremtools.Revit;

/// <summary>Tar imot forespørsler fra pipen. Kjører på pipe-tråden og rører aldri Revit-API-et selv.</summary>
internal sealed class RequestHandler(IReadOnlyDictionary<string, IRevitTool> tools, RevitDispatcher dispatcher, SessionState state)
{
    public async Task<PipeResponse> HandleAsync(PipeRequest request, CancellationToken ct)
    {
        if (request.Tool == PipeJson.HelloTool)
        {
            return PipeResponse.Success(request.Id, state.ToHello());
        }

        if (!tools.TryGetValue(request.Tool, out var tool))
        {
            return PipeResponse.Failure(request.Id, $"Unknown tool in Revit add-in: {request.Tool}. Update the add-in.");
        }

        var args = request.Args ?? new JsonObject();
        AddinLog.Write($"Start {tool.Name}");
        try
        {
            var (result, timings) = await dispatcher.InvokeAsync(app => tool.Execute(app, args), ct).ConfigureAwait(false);
            AddinLog.Write($"Ferdig {tool.Name}: kø {timings.QueueMs} ms, Revit {timings.ExecuteMs} ms");
            return PipeResponse.Success(request.Id, result, timings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AddinLog.Write($"Feil i {tool.Name}: {ex}");
            return PipeResponse.Failure(request.Id, $"{ex.GetType().Name}: {ex.Message}");
        }
    }
}
