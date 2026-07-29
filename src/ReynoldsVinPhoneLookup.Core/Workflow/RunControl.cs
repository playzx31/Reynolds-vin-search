namespace ReynoldsVinPhoneLookup.Core.Workflow;

/// <summary>
/// Thread-safe pause/resume/stop signaling for a running <see cref="BatchRunner"/>. Pause takes
/// effect at the next row boundary (the current VIN's atomic step finishes first, never mid-step)
/// and never types another VIN while paused. Stop prevents any further Reynolds input immediately.
/// </summary>
public sealed class RunControl
{
    private readonly object _lock = new();
    private bool _pauseRequested;
    private bool _stopRequested;
    private TaskCompletionSource _resumeSignal = NewSignal();

    public bool IsPauseRequested
    {
        get { lock (_lock) return _pauseRequested; }
    }

    public bool IsStopRequested
    {
        get { lock (_lock) return _stopRequested; }
    }

    public void Pause()
    {
        lock (_lock)
        {
            _pauseRequested = true;
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            _pauseRequested = false;
            _resumeSignal.TrySetResult();
            _resumeSignal = NewSignal();
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _stopRequested = true;
            _pauseRequested = false;
            _resumeSignal.TrySetResult();
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _pauseRequested = false;
            _stopRequested = false;
            _resumeSignal = NewSignal();
        }
    }

    /// <summary>Blocks (without polling/hammering anything) until resumed or stopped, if currently paused.</summary>
    public async Task WaitIfPausedAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task signal;
            lock (_lock)
            {
                if (!_pauseRequested || _stopRequested)
                {
                    return;
                }

                signal = _resumeSignal.Task;
            }

            await signal.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
