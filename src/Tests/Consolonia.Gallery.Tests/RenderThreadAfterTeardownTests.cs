using System;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Threading;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class RenderThreadAfterTeardownTests : ConsoloniaAppTestBase<App>
    {
        public RenderThreadAfterTeardownTests() : base(new PixelBufferSize(80, 40))
        {
            Args = Array.Empty<string>();
        }

        // A thread left over from the app that just stopped, still ticking the render loop, reads
        // Dispatcher.UIThread. The first thread to read it after a reset owns the dispatcher the next
        // app starts on, so the next SetUpApp fails on whichever cycle that thread wins the race.
        // The case tears its own app down, resets the dispatcher the way SetUpApp does, and looks for an
        // owner. Any thread that takes it fails the case; the test cannot tell which thread it was. The
        // window was about 30 ms in the runs that failed, so it keeps looking for a second, over thirty
        // ticks. A loaded machine can still starve the old thread for that long, so this is a timing
        // check that can miss the bug. Which thread does the reset makes no difference, SetUpApp resets
        // again on the app thread.
        [Test]
        public async Task NothingTakesDispatcherAfterAppStops()
        {
            await TearDownApp();
            try
            {
                typeof(Dispatcher)
                    .GetMethod("ResetForUnitTests", BindingFlags.Static | BindingFlags.NonPublic)!
                    .Invoke(null, null);

                MethodInfo tryGetUiThread = typeof(Dispatcher)
                    .GetMethod("TryGetUIThread", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
                object owner = null;
                for (int attempt = 0; attempt < 100 && owner == null; attempt++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(10));
                    owner = tryGetUiThread.Invoke(null, null);
                }

                Assert.That(owner, Is.Null, "the UI dispatcher was initialized on a thread after the app stopped");
            }
            finally
            {
                // The base class tears the app down once more after the case.
                await SetUpApp();
            }
        }
    }
}