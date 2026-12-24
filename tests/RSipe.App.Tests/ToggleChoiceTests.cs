using RSipe.Client.Services;

namespace RSipe.App.Tests;

public sealed class ToggleChoiceTests
{
    [Fact]
    public async Task ToggleAsync_DuringARunningSave_SendsTheToggleAfterIt()
    {
        var saved = new List<int>();
        var answers = new Queue<TaskCompletionSource<ApiOutcome>>([new(), new()]);
        var first = answers.Peek();
        var choice = new ToggleChoice<int, int>(0, (set, item) => set | item, set =>
        {
            saved.Add(set);
            return answers.Dequeue().Task;
        });
        var second = answers.Last();

        var toggling = choice.ToggleAsync(1);
        await choice.ToggleAsync(2);

        first.SetResult(ApiOutcome.Ok);
        second.SetResult(ApiOutcome.Ok);
        await toggling;

        Assert.Equal([1, 3], saved);
    }

    [Fact]
    public async Task Running_WhileTheSaveRuns_IsSetThenNullAfter()
    {
        var answer = new TaskCompletionSource<ApiOutcome>();
        var choice = new ToggleChoice<int, int>(0, (set, item) => set | item, _ => answer.Task);

        var toggling = choice.ToggleAsync(1);

        Assert.NotNull(choice.Running);
        Assert.False(choice.Running!.IsCompleted);
        answer.SetResult(ApiOutcome.Ok);
        await toggling;
        Assert.Null(choice.Running);
    }

    [Fact]
    public async Task ToggleAsync_WhenTheSaveFails_SetsFailedAndPutsTheSetBack()
    {
        var choice = new ToggleChoice<int, int>(1, (set, item) => set | item, _ => Task.FromResult(ApiOutcome.Failed));

        Assert.Equal(ApiOutcome.Failed, await choice.ToggleAsync(2));
        Assert.True(choice.Failed);
        Assert.Equal(1, choice.Shown);
        Assert.Null(choice.Running);
    }

    // The window between the save loop's task completing and its caller clearing Running: a toggle there must
    // still save. The pumped context holds the caller's continuation back, so the test stands in the window.
    [Fact]
    public async Task ToggleAsync_InTheWindowAfterALoopEnded_StillSaves()
    {
        var previous = SynchronizationContext.Current;
        var context = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var saved = new List<int>();
            var first = new TaskCompletionSource<ApiOutcome>();
            var second = new TaskCompletionSource<ApiOutcome>();
            var answers = new Queue<TaskCompletionSource<ApiOutcome>>([first, second]);
            var choice = new ToggleChoice<int, int>(0, (set, item) => set | item, set =>
            {
                saved.Add(set);
                return answers.Dequeue().Task;
            });

            var toggling = choice.ToggleAsync(1);
            context.Complete(first);
            context.RunNext();
            Assert.True(choice.Running!.IsCompleted);

            var late = choice.ToggleAsync(2);
            context.Complete(second);
            while ((!toggling.IsCompleted || !late.IsCompleted) && context.Count > 0)
            {
                context.RunNext();
            }

            Assert.Equal([1, 3], saved);
            Assert.True(toggling.IsCompleted);
            Assert.True(late.IsCompleted);
            Assert.Equal(ApiOutcome.Ok, await toggling);
            Assert.Equal(ApiOutcome.Ok, await late);
            Assert.Null(choice.Running);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    // Posts every continuation to a queue the test runs by hand, so a continuation waits until the test says so.
    // A task is completed, and a posted continuation runs, with this context not current: .NET runs a
    // continuation inline when its captured context is current, and inline would skip the queue.
    private sealed class PumpContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _pending = new();

        public int Count
        {
            get
            {
                lock (_pending)
                {
                    return _pending.Count;
                }
            }
        }

        public override void Post(SendOrPostCallback d, object? state)
        {
            lock (_pending)
            {
                _pending.Enqueue((d, state));
            }
        }

        public void RunNext()
        {
            (SendOrPostCallback Callback, object? State) next;
            lock (_pending)
            {
                next = _pending.Dequeue();
            }

            WithoutCurrent(() => next.Callback(next.State));
        }

        public void Complete(TaskCompletionSource<ApiOutcome> source) => WithoutCurrent(() => source.SetResult(ApiOutcome.Ok));

        private static void WithoutCurrent(Action action)
        {
            var current = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                action();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(current);
            }
        }
    }
}
