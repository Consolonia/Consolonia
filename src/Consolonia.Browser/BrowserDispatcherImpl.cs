using System;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Threading;

namespace Consolonia.Browser
{
    /// <summary>
    ///     Runs Avalonia's dispatcher on the browser's event loop. There is no loop to block in: each signal
    ///     and timer is a browser task that calls back into the dispatcher, as in Avalonia.Browser.
    /// </summary>
    [SupportedOSPlatform("browser")]
    internal sealed class BrowserDispatcherImpl : IDispatcherImpl
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private bool _signaled;

        public BrowserDispatcherImpl()
        {
            BrowserInterop.SetSignalCallback(OnSignal);
            BrowserInterop.SetTimerCallback(OnTimer);
        }

        // single-threaded WebAssembly: every call comes from the browser's main thread
        public bool CurrentThreadIsLoopThread => true;

        public event Action Signaled;

        public event Action Timer;

        public long Now => _clock.ElapsedMilliseconds;

        public void Signal()
        {
            if (_signaled)
                return;
            _signaled = true;
            BrowserInterop.Signal();
        }

        public void UpdateTimer(long? dueTimeInMs)
        {
            if (dueTimeInMs is not { } dueTime)
            {
                BrowserInterop.ClearTimer();
                return;
            }

            BrowserInterop.SetTimer((int)Math.Clamp(dueTime - Now, 0, int.MaxValue));
        }

        private void OnSignal()
        {
            _signaled = false;
            Signaled?.Invoke();
        }

        private void OnTimer()
        {
            Timer?.Invoke();
        }
    }
}
