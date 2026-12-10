using System;
using System.Threading;
using Avalonia.Rendering;

namespace Consolonia.Core.Infrastructure
{
    /// <summary>
    ///     Wraps <see cref="SleepLoopRenderTimer" /> so that it can be stopped for good. After
    ///     <see cref="Stop" /> returns normally, and was not called from inside a callback, no callback is
    ///     running and none will start again, whatever the render loop does with <see cref="Tick" /> afterwards.
    ///     A <see cref="Stop" /> whose wait was cancelled has stopped new callbacks but not waited for the
    ///     running one. <see cref="Dispose" /> stops the timer the same way but never waits.
    /// </summary>
    /// <remarks>
    ///     The render loop sets and clears <see cref="Tick" /> from any thread, including from inside a tick.
    ///     Stopping by replacing the callback therefore races with it, and a tick that is in flight cannot be
    ///     waited for. Here the inner timer always ticks <see cref="OnInnerTick" />, which decides under a lock
    ///     whether to call the render loop's callback and counts the callbacks that are running.
    /// </remarks>
    internal sealed class StoppableRenderTimer : IRenderTimer, IDisposable
    {
        // The timer whose callback this thread is running, so Stop does not wait for its own caller.
        [ThreadStatic] private static StoppableRenderTimer _tickingTimer;

        private readonly ManualResetEventSlim _idle = new(true);
        private readonly SleepLoopRenderTimer _inner;
        private readonly object _lock = new();
        private readonly Action<TimeSpan> _onInnerTick;
        private bool _disposed;
        private int _running;
        private bool _stopped;
        private Action<TimeSpan> _tick;
        private int _waiting;

        public StoppableRenderTimer(int fps)
        {
            _inner = new SleepLoopRenderTimer(fps);
            _onInnerTick = OnInnerTick;
        }

        public Action<TimeSpan> Tick
        {
            get
            {
                lock (_lock)
                {
                    return _tick;
                }
            }
            set
            {
                lock (_lock)
                {
                    // A stopped timer ignores the render loop for good; it must not start ticking again.
                    if (_stopped)
                        return;
                    _tick = value;
                    _inner.Tick = value == null ? null : _onInnerTick;
                }
            }
        }

        public bool RunsInBackground => _inner.RunsInBackground;

        /// <summary>
        ///     Stops the timer permanently and waits for a callback that is running to return. When called
        ///     from inside this timer's own callback it does not wait for it, because that would wait for
        ///     itself; that callback finishes normally and no other starts. After <see cref="Dispose" /> it
        ///     does not wait either.
        /// </summary>
        /// <exception cref="OperationCanceledException">
        ///     <paramref name="cancellationToken" /> was cancelled before or while the wait for a running
        ///     callback. A timer that is idle or disposed, or a stop from inside its own callback, does not wait
        ///     and does not throw. The timer is stopped by then; only the wait was given up.
        /// </exception>
        public void Stop(CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                StopUnderLock();
                // Nothing running: a token that is already cancelled changes nothing.
                if (_running == 0 || _disposed || _tickingTimer == this)
                    return;
                _waiting++;
            }

            try
            {
                _idle.Wait(cancellationToken);
            }
            finally
            {
                lock (_lock)
                {
                    _waiting--;
                    DisposeIdleIfUnused();
                }
            }
        }

        /// <summary>
        ///     Stops the timer permanently like <see cref="Stop" />, but does not wait for a callback that is
        ///     running.
        /// </summary>
        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed)
                    return;
                _disposed = true;
                StopUnderLock();
                DisposeIdleIfUnused();
            }
        }

        private void StopUnderLock()
        {
            _stopped = true;
            _tick = null;
            _inner.Tick = null;
        }

        // A callback that is still running sets _idle when it returns, and a Stop that is still waiting
        // waits on it, so whichever of Dispose, that callback or that Stop finishes last disposes it.
        private void DisposeIdleIfUnused()
        {
            if (_disposed && _running == 0 && _waiting == 0)
                _idle.Dispose();
        }

        private void OnInnerTick(TimeSpan time)
        {
            Action<TimeSpan> tick;
            lock (_lock)
            {
                tick = _tick;
                if (_stopped || tick == null)
                    return;
                _running++;
                _idle.Reset();
            }

            StoppableRenderTimer outer = _tickingTimer;
            _tickingTimer = this;
            try
            {
                tick(time);
            }
            finally
            {
                _tickingTimer = outer;
                lock (_lock)
                {
                    if (--_running == 0)
                        _idle.Set();
                    DisposeIdleIfUnused();
                }
            }
        }
    }
}
