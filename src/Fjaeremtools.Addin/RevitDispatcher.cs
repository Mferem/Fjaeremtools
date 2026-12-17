using System.Collections.Concurrent;
using System.Diagnostics;
using Autodesk.Revit.UI;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Revit;

/// <summary>
/// Sender jobber fra pipe-tråden over til Revit sin tråd via ExternalEvent.
/// All bruk av Revit-API-et skjer i Execute, som Revit kaller på sin egen tråd når den er ledig.
/// </summary>
internal sealed class RevitDispatcher : IExternalEventHandler, IDisposable
{
    private readonly ConcurrentQueue<WorkItem> _queue = new();
    private readonly ExternalEvent _event;

    /// <summary>Må lages i API-kontekst, f.eks. i OnStartup.</summary>
    public RevitDispatcher()
    {
        _event = ExternalEvent.Create(this);
    }

    public Task<(T Result, Timings Timings)> InvokeAsync<T>(Func<UIApplication, T> work, CancellationToken ct)
    {
        var item = new WorkItem<T>(work, ct);
        _queue.Enqueue(item);
        var request = _event.Raise();
        if (request == ExternalEventRequest.Denied)
        {
            item.Fail(new InvalidOperationException("Revit refused the request (the add-in is shutting down)."));
        }
        // Accepted, Pending (allerede varslet) og TimedOut: jobben ligger i køen og kjøres ved neste Execute.
        return item.Task;
    }

    public void Execute(UIApplication app)
    {
        while (_queue.TryDequeue(out var item))
        {
            item.Run(app);
        }
    }

    public string GetName() => "Fjaeremtools";

    public void Dispose() => _event.Dispose();

    private abstract class WorkItem
    {
        public abstract void Run(UIApplication app);
    }

    private sealed class WorkItem<T>(Func<UIApplication, T> work, CancellationToken ct) : WorkItem
    {
        // RunContinuationsAsynchronously: koden som venter skal ikke fortsette på Revit sin tråd.
        private readonly TaskCompletionSource<(T, Timings)> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Stopwatch _queued = Stopwatch.StartNew();

        public Task<(T, Timings)> Task => _tcs.Task;

        public void Fail(Exception ex) => _tcs.TrySetException(ex);

        public override void Run(UIApplication app)
        {
            var timings = new Timings { QueueMs = _queued.ElapsedMilliseconds };
            if (ct.IsCancellationRequested)
            {
                _tcs.TrySetCanceled(ct);
                return;
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var result = work(app);
                timings.ExecuteMs = sw.ElapsedMilliseconds;
                _tcs.TrySetResult((result, timings));
            }
            catch (Exception ex)
            {
                _tcs.TrySetException(ex);
            }
        }
    }
}
