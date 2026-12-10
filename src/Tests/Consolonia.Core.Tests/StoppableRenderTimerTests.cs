using System;
using System.Threading;
using System.Threading.Tasks;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class StoppableRenderTimerTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        // Fast ticks keep the cases short. Each case has its own timer; its inner thread stays parked on a
        // wake event after the case, as a background thread, until the process exits.
        // The events are not disposed: a callback that outlives a failed assertion would otherwise set a
        // disposed event on the timer thread. They hold no handle until WaitHandle is read.
        private static StoppableRenderTimer CreateTimer()
        {
            return new StoppableRenderTimer(200);
        }

        // Arms the timer with a callback that counts itself and blocks until released, and returns once the
        // first call has entered it.
        private static (ManualResetEventSlim Release, Counter Calls) StartBlockingTick(StoppableRenderTimer timer)
        {
            var entered = new ManualResetEventSlim();
            var release = new ManualResetEventSlim();
            var calls = new Counter();
            timer.Tick = _ =>
            {
                Interlocked.Increment(ref calls.Value);
                entered.Set();
                release.Wait(Timeout);
            };
            Assert.That(entered.Wait(Timeout), Is.True);
            return (release, calls);
        }

        [Test]
        public void StopOnIdleTimerReturns()
        {
            StoppableRenderTimer timer = CreateTimer();

            Assert.That(Task.Run(() => timer.Stop()).Wait(Timeout), Is.True);
        }

        [Test]
        public void StopWhenRenderLoopAlreadyClearedTickReturns()
        {
            StoppableRenderTimer timer = CreateTimer();
            var ticked = new ManualResetEventSlim();
            timer.Tick = _ => ticked.Set();
            Assert.That(ticked.Wait(Timeout), Is.True);

            // What the render loop does when it has nothing left to draw.
            timer.Tick = null;

            Assert.That(Task.Run(() => timer.Stop()).Wait(Timeout), Is.True);
        }

        [Test]
        public void StopWaitsForTickInFlight()
        {
            StoppableRenderTimer timer = CreateTimer();
            (ManualResetEventSlim release, Counter calls) = StartBlockingTick(timer);

            Task stop = Task.Run(() => timer.Stop());
            // Stop clears the callback before it waits: this observes that the timer is stopped.
            Assert.That(SpinWait.SpinUntil(() => timer.Tick == null, Timeout), Is.True);
            Assert.That(stop.Wait(TimeSpan.FromMilliseconds(300)), Is.False,
                "Stop returned while a tick was still running");

            release.Set();
            Assert.That(stop.Wait(Timeout), Is.True);
            int afterStop = Volatile.Read(ref calls.Value);
            Thread.Sleep(200);
            Assert.That(Volatile.Read(ref calls.Value), Is.EqualTo(afterStop), "the timer ticked after Stop returned");
        }

        [Test]
        public void StopWithAlreadyCancelledTokenOnIdleTimerReturns()
        {
            StoppableRenderTimer timer = CreateTimer();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.That(() => timer.Stop(cts.Token), Throws.Nothing);
        }

        [Test]
        public void TickSetAfterStopNeverRuns()
        {
            StoppableRenderTimer timer = CreateTimer();
            timer.Stop();
            var calls = new Counter();

            // The old render loop wakes up after the stop and arms the timer again.
            timer.Tick = _ => Interlocked.Increment(ref calls.Value);

            Thread.Sleep(300);
            Assert.That(Volatile.Read(ref calls.Value), Is.Zero);
            Assert.That(timer.Tick, Is.Null);
        }

        [Test]
        public void TickReplacedWhileStoppingDoesNotRunAgain()
        {
            StoppableRenderTimer timer = CreateTimer();
            (ManualResetEventSlim release, _) = StartBlockingTick(timer);
            var lateCalls = new Counter();

            Task stop = Task.Run(() => timer.Stop());
            // The render loop sets its callback while the tick is still running and the stop is waiting.
            // Stop clears the callback before it waits: wait for that stopped state before replacing it.
            Assert.That(SpinWait.SpinUntil(() => timer.Tick == null, Timeout), Is.True);
            timer.Tick = _ => Interlocked.Increment(ref lateCalls.Value);
            release.Set();

            Assert.That(stop.Wait(Timeout), Is.True);
            Thread.Sleep(200);
            Assert.That(Volatile.Read(ref lateCalls.Value), Is.Zero);
        }

        [Test]
        public void StopFromInsideTickDoesNotWaitForItself()
        {
            StoppableRenderTimer timer = CreateTimer();
            var stopped = new ManualResetEventSlim();
            timer.Tick = _ =>
            {
                timer.Stop();
                stopped.Set();
            };

            Assert.That(stopped.Wait(Timeout), Is.True);
        }

        [Test]
        public void CancellingTheWaitThrowsAndTimerStaysStopped()
        {
            StoppableRenderTimer timer = CreateTimer();
            (ManualResetEventSlim release, Counter calls) = StartBlockingTick(timer);

            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            Assert.Throws<OperationCanceledException>(() => timer.Stop(cts.Token));

            // Cancelling gave up only the wait: the timer must not be armed again.
            timer.Tick = _ => Interlocked.Increment(ref calls.Value);
            Assert.That(timer.Tick, Is.Null);

            release.Set();
            Thread.Sleep(200);
            Assert.That(Volatile.Read(ref calls.Value), Is.EqualTo(1));
        }

        [Test]
        public void TicksReachTheCallbackUntilStopped()
        {
            StoppableRenderTimer timer = CreateTimer();
            var enough = new CountdownEvent(3);
            var calls = new Counter();
            timer.Tick = _ =>
            {
                Interlocked.Increment(ref calls.Value);
                if (!enough.IsSet)
                    enough.Signal();
            };

            Assert.That(enough.Wait(Timeout), Is.True);
            timer.Stop();
            int afterStop = Volatile.Read(ref calls.Value);
            Thread.Sleep(100);
            Assert.That(Volatile.Read(ref calls.Value), Is.EqualTo(afterStop));
        }

        [Test]
        public void StopDoesNotSkipTheWaitForAnotherTimersTick()
        {
            StoppableRenderTimer timerA = CreateTimer();
            StoppableRenderTimer timerB = CreateTimer();
            var enteredB = new ManualResetEventSlim();
            var releaseB = new ManualResetEventSlim();
            var stoppingB = new ManualResetEventSlim();
            var returnedFromStopB = new ManualResetEventSlim();
            timerB.Tick = _ =>
            {
                enteredB.Set();
                releaseB.Wait(Timeout);
            };
            Assert.That(enteredB.Wait(Timeout), Is.True);

            // Timer A's callback stops timer B while B's callback is still running: that is not a stop from
            // inside B's own callback, so it has to wait for B.
            timerA.Tick = _ =>
            {
                if (stoppingB.IsSet)
                    return;
                stoppingB.Set();
                timerB.Stop();
                returnedFromStopB.Set();
            };
            Assert.That(stoppingB.Wait(Timeout), Is.True);
            // Stop clears the callback before it waits: this observes that the timer is stopped.
            Assert.That(SpinWait.SpinUntil(() => timerB.Tick == null, Timeout), Is.True);

            Assert.That(returnedFromStopB.Wait(TimeSpan.FromMilliseconds(300)), Is.False,
                "Stop returned while another timer's tick was still running");
            releaseB.Set();
            Assert.That(returnedFromStopB.Wait(Timeout), Is.True);
            timerA.Stop();
        }

        [Test]
        public void DisposeTwiceAndStopAfterDisposeDoNotThrow()
        {
            StoppableRenderTimer timer = CreateTimer();
            var ticked = new ManualResetEventSlim();
            timer.Tick = _ => ticked.Set();
            Assert.That(ticked.Wait(Timeout), Is.True);

            timer.Dispose();
            timer.Dispose();

            Assert.That(() => timer.Stop(), Throws.Nothing);
            timer.Tick = _ => ticked.Set();
            Assert.That(timer.Tick, Is.Null);
        }

        [Test]
        public void DisposeFromInsideTickDoesNotThrow()
        {
            StoppableRenderTimer timer = CreateTimer();
            var disposed = new ManualResetEventSlim();
            timer.Tick = _ =>
            {
                // An exception here escapes to the timer thread; disposed is only set if both calls return.
                timer.Dispose();
                timer.Stop();
                disposed.Set();
            };

            Assert.That(disposed.Wait(Timeout), Is.True);
        }

        private sealed class Counter
        {
            public int Value;
        }
    }
}
