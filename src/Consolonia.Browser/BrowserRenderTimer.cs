using System;
using System.Runtime.Versioning;
using Avalonia.Rendering;

namespace Consolonia.Browser
{
    /// <summary>
    ///     Ticks the render loop from the browser's animation frames, on the main thread.
    /// </summary>
    [SupportedOSPlatform("browser")]
    internal sealed class BrowserRenderTimer(int fps) : IRenderTimer
    {
        private Action<TimeSpan> _tick;

        public Action<TimeSpan> Tick
        {
            get => _tick;
            set
            {
                _tick = value;
                if (value == null)
                    BrowserInterop.StopFrames();
                else
                    BrowserInterop.StartFrames(OnFrame, fps);
            }
        }

        public bool RunsInBackground => false;

        private void OnFrame(double timeMs)
        {
            _tick?.Invoke(TimeSpan.FromMilliseconds(timeMs));
        }
    }
}
