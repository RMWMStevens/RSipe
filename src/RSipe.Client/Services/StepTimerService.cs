using RSipe.Lib.Timers;

namespace RSipe.Client.Services;

/// <summary>
/// The step timers of the app, on every page: starts, pauses, resumes and stops them, counts them
/// down, and keeps them on the device so they survive a restart. The rules and the stored text are in
/// <see cref="TimerSet"/> and <see cref="TimerText"/>; the chime, the vibration and the screen wake lock are in
/// js/step-timers.js (<see cref="StepTimerScript"/>).
/// </summary>
/// <remarks>
/// Nothing runs before the first render (docs/fast-start.md): <c>StepTimerBar</c> calls
/// <see cref="StartupAsync"/> after it, and that loads the script only when a timer exists. A timer's
/// time left is always worked out from its end time and the clock. The tick only decides when to look.
/// </remarks>
public sealed class StepTimerService(BrowserStorage storage, ILogger<StepTimerService> logger)
{
    private const string StorageKey = "rsipe.timers";

    // A second shows a running timer's countdown. With only done timers left, once in 30 s is enough to
    // keep "Done, 5 min ago" right.
    private static readonly TimeSpan RunningTick = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DoneTick = TimeSpan.FromSeconds(30);

    private TimerSet? _set;
    private bool _scriptReady;
    private bool _scriptFailed;
    private bool _cookingOpen;
    private bool _looping;
    private bool? _screenSent;
    private CancellationTokenSource? _wake;

    /// <summary>Raised after every change and every tick, so the screens can draw the new time.</summary>
    public event Action? Changed;

    /// <summary>Raised when timers reached their end, with those timers.</summary>
    public event Action<IReadOnlyList<StepTimer>>? Alerted;

    /// <summary>The timers, in the order they started. Empty until <see cref="StartupAsync"/> read them.</summary>
    public IReadOnlyList<StepTimer> Timers => _set?.Timers ?? [];

    public static DateTimeOffset Now => DateTimeOffset.UtcNow;

    public StepTimer? Find(TimerKey key) => _set?.Find(key);

    /// <summary>
    /// Reads the timers kept on the device, and, when there are any, loads the script and looks at the
    /// clock: a timer that ended while the app was closed sounds now. Called after the first render.
    /// </summary>
    public async Task StartupAsync()
    {
        Load();
        if (_set!.Timers.Count > 0)
        {
            await RefreshAsync(changed: false);
        }
    }

    /// <summary>
    /// Loads the script ahead of the first tap, so the tap that starts a timer can wake the audio and
    /// take the screen lock at once: Safari only allows both inside a tap.
    /// </summary>
    public Task PrepareAsync() => EnsureScriptAsync();

    /// <summary>
    /// Tells the script that cooking mode opened or closed, so it holds the screen lock for it, beside the
    /// timers' own reason. Opening goes straight on when the script is loaded already, so a call from a tap
    /// asks for the lock inside the tap. Closing does nothing when the script never loaded. The script gets
    /// the latest state, so a close during the load is not undone when the load ends.
    /// </summary>
    public async Task CookingOpenAsync(bool open)
    {
        _cookingOpen = open;
        if (open)
        {
            await EnsureScriptAsync();
        }
        if (_scriptReady)
        {
            var latest = _cookingOpen;
            Call(() => StepTimerScript.Cooking(latest));
        }
    }

    /// <summary>Scrolls a step of the recipe page into view, for a tap on a row of the timers bar.</summary>
    public async Task ScrollToAsync(string elementId)
    {
        await EnsureScriptAsync();
        if (_scriptReady)
        {
            Call(() => StepTimerScript.ScrollTo(elementId));
        }
    }

    /// <summary>
    /// Starts a timer for a step. A step has at most one: a second start does nothing. Call it straight
    /// from the tap, so the audio and the screen lock are asked for inside the tap.
    /// </summary>
    public async Task StartAsync(TimerKey key, string recipeName, int minutes)
    {
        Load();
        if (!_set!.Start(key, recipeName, minutes, Now))
            return;

        // The script is loaded already when the page prepared it: then this runs inside the tap.
        var armNow = _scriptReady;
        if (armNow)
        {
            Call(StepTimerScript.Arm);
        }
        await RefreshAsync(changed: true, arm: !armNow);
    }

    public Task PauseAsync(TimerKey key)
    {
        Load();
        return _set!.Pause(key, Now) ? RefreshAsync(changed: true) : Task.CompletedTask;
    }

    public Task ResumeAsync(TimerKey key)
    {
        Load();
        return _set!.Resume(key, Now) ? RefreshAsync(changed: true) : Task.CompletedTask;
    }

    /// <summary>Removes a timer, also a done one, and silences it.</summary>
    public Task StopAsync(TimerKey key)
    {
        Load();
        if (!_set!.Stop(key))
            return Task.CompletedTask;

        if (_scriptReady)
        {
            Call(() => StepTimerScript.Silence(KeyText(key)));
        }
        return RefreshAsync(changed: true);
    }

    /// <summary>A recipe made on this device got its id on the server: its timers go on under that id.</summary>
    public Task RenameAsync(int recipeId, int newId)
    {
        Load();
        var moved = _set!.Rename(recipeId, newId);
        if (moved.Count == 0)
            return Task.CompletedTask;

        if (_scriptReady)
        {
            // The script knows a timer by its key, so a ringing one stops under the old key.
            foreach (var key in moved)
            {
                Call(() => StepTimerScript.Silence(KeyText(key)));
            }
        }

        return RefreshAsync(changed: true);
    }

    /// <summary>
    /// Removes every timer and silences them, for every end of a session: the timers keep a recipe's name,
    /// and the next person on the device must not see it. The stored text is replaced also when no
    /// timer was readable: a damaged record keeps its name too.
    /// </summary>
    public Task ClearAsync()
    {
        Load();
        storage.Set(StorageKey, TimerText.Encode([]));
        var keys = _set!.Timers.Select(timer => timer.Key).ToArray();
        foreach (var key in keys)
        {
            _set.Stop(key);
            if (_scriptReady)
            {
                Call(() => StepTimerScript.Silence(KeyText(key)));
            }
        }

        return keys.Length > 0 ? RefreshAsync(changed: true) : Task.CompletedTask;
    }

    private void Load() => _set ??= new TimerSet(TimerText.Decode(storage.Get(StorageKey)));

    private async Task RefreshAsync(bool changed, bool arm = false)
    {
        var set = _set!;
        var alerts = set.Settle(Now);
        if (changed || alerts.Count > 0)
        {
            storage.Set(StorageKey, TimerText.Encode(set.Timers));
        }
        if (changed)
        {
            WakeLoop();
        }

        Changed?.Invoke();

        if (set.Timers.Count > 0 && !_scriptReady)
        {
            await EnsureScriptAsync();
        }

        if (_scriptReady)
        {
            if (arm)
            {
                Call(StepTimerScript.Arm);
            }
            foreach (var alert in alerts)
            {
                Call(() => StepTimerScript.Ring(KeyText(alert.Key), alert.EndsAt.ToUnixTimeMilliseconds()));
            }

            var screenWanted = set.NeedsScreenOn(Now);
            if (_screenSent != screenWanted)
            {
                _screenSent = screenWanted;
                Call(() => StepTimerScript.HoldScreen(screenWanted));
            }
        }

        if (alerts.Count > 0)
        {
            Alerted?.Invoke(alerts);
        }

        StartLoop();
    }

    private void WakeLoop() => _wake?.Cancel();

    private void StartLoop()
    {
        if (_looping || _set!.Timers.Count == 0)
            return;

        _looping = true;
        _ = LoopAsync();
    }

    // Runs while a timer counts down, and slowly while only done timers are left. A paused timer needs no tick.
    private async Task LoopAsync()
    {
        try
        {
            while (true)
            {
                var delay = _set!.AnyRunning ? RunningTick
                    : _set.Timers.Any(timer => timer.State == TimerState.Done) ? DoneTick
                    : (TimeSpan?)null;
                if (delay is not { } wait)
                    break;

                await WaitAsync(wait);
                await RefreshAsync(changed: false);
            }
        }
        catch (Exception exception)
        {
            // The loop starts again with the next change. Without this the task's error would go unseen.
            logger.LogError(exception, "Step timer tick stopped");
        }
        finally
        {
            _looping = false;
        }
    }

    // Waits for the next tick. A change wakes the loop early: it may need a faster tick, as when a new
    // timer starts while only done timers are left, or may have no timer left to count.
    private async Task WaitAsync(TimeSpan wait)
    {
        var wake = new CancellationTokenSource();
        _wake = wake;
        try
        {
            await Task.Delay(wait, wake.Token);
        }
        catch (OperationCanceledException)
        {
            // Woken by a change.
        }
        finally
        {
            _wake = null;
            wake.Dispose();
        }
    }

    private async Task EnsureScriptAsync()
    {
        if (_scriptReady || _scriptFailed)
            return;

        try
        {
            await StepTimerScript.LoadAsync();
            if (!_scriptReady)
            {
                StepTimerScript.Init(OnVisible);
                _scriptReady = true;
            }
        }
        catch (Exception exception)
        {
            // Offline before the first load, or blocked: the timers still count, without sound or screen lock.
            _scriptFailed = true;
            logger.LogWarning(exception, "Step timer script did not load, so timers run without sound");
        }
    }

    // The app is in the foreground again: look at the clock at once, as the ticks may have stood still.
    private async void OnVisible()
    {
        try
        {
            await RefreshAsync(changed: false);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Step timer refresh after the app became visible failed");
        }
    }

    private void Call(Action call)
    {
        try
        {
            call();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Step timer script call failed");
        }
    }

    // The script only needs a text that is the same for the same timer.
    private static string KeyText(TimerKey key) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{key.RecipeId}:{key.Step}:{key.Variation}:{key.Barcode}");
}
