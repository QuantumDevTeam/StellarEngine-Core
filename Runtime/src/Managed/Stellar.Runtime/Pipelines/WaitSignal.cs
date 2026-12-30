using System.Threading.Tasks.Sources;

using Stellar.Kernel;
using Stellar.Kernel.JobSystem;

namespace Stellar.Runtime.Pipelines;

// #<WIP>
/// <summary>
/// Wakes the one who waits before a stage. One object for every wait of a pipeline, so waiting allocates nothing.
/// </summary>
/// <remarks>
/// One waits at a time. It may wake for nothing: look at what is waited for again.
/// </remarks>
internal sealed class WaitSignal
    : IValueTaskSource
{
    private readonly Lock _gate = new();
    private readonly Timer _timer;

    // Goes on elsewhere, not on the thread that ended the job
    private ManualResetValueTaskSourceCore<bool> _source = new() { RunContinuationsAsynchronously = true };

    private bool _isAwaited;
    private bool _isSet;
    private Identifier _job;
    private bool _hasEnded;

    /// <summary>
    /// Gets <see cref="Set"/>, made once.
    /// </summary>
    public Action Setter { get; }

    /// <summary>
    /// Gets the handler of <see cref="IJobSystem.Ended"/>, made once.
    /// </summary>
    public Action<JobState> JobEnded { get; }

    /// <summary>
    /// Gets whether the job of <see cref="Watch"/> was told to have ended.
    /// </summary>
    public bool HasEnded
    {
        get
        {
            lock (_gate)
            {
                return _hasEnded;
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WaitSignal"/> class.
    /// </summary>
    public WaitSignal()
    {
        Setter = Set;
        JobEnded = OnEnded;
        _timer = new Timer(static signal => ((WaitSignal)signal!).OnTime(), this, Timeout.Infinite, Timeout.Infinite);
    }

    // Under the lock to the end: the source must not be used again while it still tells the last one
    private void Wake()
    {
        _isAwaited = false;
        _source.SetResult(true);
    }

    private void OnTime()
    {
        lock (_gate)
        {
            if (_isAwaited)
            {
                Wake();
            }
        }
    }

    private void OnEnded(JobState state)
    {
        lock (_gate)
        {
            if (state.Job != _job)
            {
                return;
            }

            _hasEnded = true;
        }

        Set();
    }

    /// <summary>
    /// Says which job is waited for now.
    /// </summary>
    /// <param name="job">The identifier of the job.</param>
    public void Watch(Identifier job)
    {
        lock (_gate)
        {
            _job = job;
            _hasEnded = false;
        }
    }

    /// <summary>
    /// Wakes the one who waits, or the next one at once. From any thread.
    /// </summary>
    public void Set()
    {
        lock (_gate)
        {
            if (_isAwaited)
            {
                Wake();
            }
            else
            {
                _isSet = true;
            }
        }
    }

    /// <summary>
    /// Waits for <see cref="Set"/>.
    /// </summary>
    /// <param name="longest">How long at most.</param>
    public ValueTask Wait(TimeSpan longest)
    {
        short version;
        lock (_gate)
        {
            if (_isSet)
            {
                _isSet = false;
                return default;
            }

            _source.Reset();
            _isAwaited = true;
            version = _source.Version;
        }

        _timer.Change(longest, Timeout.InfiniteTimeSpan);
        return new ValueTask(this, version);
    }

    ValueTaskSourceStatus IValueTaskSource.GetStatus(short token) => _source.GetStatus(token);

    void IValueTaskSource.OnCompleted(
        Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        _source.OnCompleted(continuation, state, token, flags);
    }

    void IValueTaskSource.GetResult(short token) => _source.GetResult(token);
}
