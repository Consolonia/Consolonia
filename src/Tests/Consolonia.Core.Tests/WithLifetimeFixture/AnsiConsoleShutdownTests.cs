using System;
using System.Collections.Generic;
using System.Reflection;
using Avalonia.Controls.Platform;
using Avalonia.Threading;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

namespace Consolonia.Core.Tests.WithLifetimeFixture
{
    /// <summary>
    ///     Runs with the lifetime fixture because the first dispatcher that is created becomes the UI thread's.
    /// </summary>
    [TestFixture]
    public class AnsiConsoleShutdownTests
    {
        [Test]
        [RequiresThread]
        [Timeout(10000)]
        public void EventsAreDroppedOnceTheDispatcherHasShutDown()
        {
            var dispatcher = (Dispatcher)typeof(Dispatcher)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(IDispatcherImpl)], null)
                .Invoke([new ManagedDispatcherImpl(null)]);
            dispatcher.InvokeShutdown();
            bool hasRun = false;
            var reported = new List<Exception>();
            List<Action> events = [() => hasRun = true];

            bool isDispatcherRunning = AnsiConsole.DispatchEvents(events,
                action => dispatcher.InvokeAsync(action, DispatcherPriority.Input).GetTask().GetAwaiter().GetResult(),
                reported.Add);

            Assert.That(isDispatcherRunning, Is.False);
            Assert.That(hasRun, Is.False);
            Assert.That(events, Is.Empty);
            Assert.That(reported, Is.Empty);
        }
    }
}