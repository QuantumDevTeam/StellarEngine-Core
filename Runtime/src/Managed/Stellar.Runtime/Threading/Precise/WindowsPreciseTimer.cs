using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32.SafeHandles;

namespace Stellar.Runtime.Threading.Precise;

/// <summary>
/// The waitable timer of high resolution of Windows, there since Windows 10 1803: it ends a sleep within a millisecond,
/// where a usual one takes up to 16.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsPreciseTimer
    : PreciseTimer
{
    private const uint HighResolution = 0x2;
    private const uint AllAccess = 0x1F0003;

    // The system ends the sleep even if the timer never does
    private static readonly TimeSpan Reserve = TimeSpan.FromMilliseconds(20);

    private readonly TimerHandle _timer;

    // What WaitAny takes, kept to allocate nothing: the signal, then the timer
    private readonly WaitHandle[] _handles;

    private WindowsPreciseTimer(TimerHandle timer)
    {
        _timer = timer;
        _handles = [timer, timer];
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(
        IntPtr attributes, IntPtr name, uint flags, uint access);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(
        SafeWaitHandle timer, in long due, int period, IntPtr routine, IntPtr argument,
        [MarshalAs(UnmanagedType.Bool)] bool resume);

    /// <summary>
    /// Makes a timer.
    /// </summary>
    /// <returns>The timer, or <c>null</c> on a Windows without it.</returns>
    public static new PreciseTimer? TryCreate()
    {
        SafeWaitHandle handle = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, HighResolution, AllAccess);
        if (!handle.IsInvalid)
        {
            return new WindowsPreciseTimer(new TimerHandle(handle));
        }

        handle.Dispose();
        return null;
    }

    /// <inheritdoc/>
    public override bool Sleep(WaitHandle signal, TimeSpan time)
    {
        // Below zero: from now on, in steps of 100 ns, as TimeSpan counts
        long due = -time.Ticks;
        if (!SetWaitableTimer(_timer.SafeWaitHandle, in due, 0, IntPtr.Zero, IntPtr.Zero, false))
        {
            return signal.WaitOne(time);
        }

        _handles[0] = signal;
        return WaitHandle.WaitAny(_handles, time + Reserve) == 0;
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _timer.Dispose();
    }

    private sealed class TimerHandle
        : WaitHandle
    {
        public TimerHandle(SafeWaitHandle handle)
        {
            SafeWaitHandle = handle;
        }
    }
}
