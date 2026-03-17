using System.Collections.Concurrent;
using PcControl.Core.Infrastructure;

namespace PcControl.Core.Tests;

public sealed class AsyncRelayCommandTests
{
    [Fact]
    public void NotifyCanExecuteChanged_PostsBackToCapturedSynchronizationContext()
    {
        var originalContext = SynchronizationContext.Current;
        var trackingContext = new TrackingSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(trackingContext);

        try
        {
            var command = new AsyncRelayCommand(() => Task.CompletedTask);
            var notifications = 0;
            command.CanExecuteChanged += (_, _) => notifications++;

            SynchronizationContext.SetSynchronizationContext(null);
            command.NotifyCanExecuteChanged();

            Assert.Equal(0, notifications);
            Assert.Equal(1, trackingContext.PostCount);

            trackingContext.DrainPostedCallbacks();

            Assert.Equal(1, notifications);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(originalContext);
        }
    }

    private sealed class TrackingSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _callbacks = new();

        public int PostCount { get; private set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            PostCount++;
            _callbacks.Enqueue((d, state));
        }

        public void DrainPostedCallbacks()
        {
            while (_callbacks.TryDequeue(out var callback))
            {
                callback.Callback(callback.State);
            }
        }
    }
}
