using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using NUnit.Framework;

namespace Consolonia.Core.Tests.WithLifetimeFixture
{
    [TestFixture]
    public class ConsoloniaLifetimeTests
    {
        // The lifetime of the fixture is never started, like in a host that has its own event loop.
        [Test]
        public void RequestsShutdownWithoutStart()
        {
            var lifetime = (ConsoloniaLifetime)Application.Current!.ApplicationLifetime!;
            int requests = 0;
            lifetime.ShutdownRequested += CountAndCancel;

            try
            {
                ((PlatformEvents)AvaloniaLocator.Current.GetRequiredService<IPlatformLifetimeEventsImpl>())
                    .RequestShutdown();
                Assert.That(requests, Is.EqualTo(1));

                lifetime.MainWindow = new Window();
                lifetime.MainWindow.Close();
                Assert.That(requests, Is.EqualTo(2));
            }
            finally
            {
                lifetime.MainWindow = null;
                lifetime.ShutdownRequested -= CountAndCancel;
            }

            return;

            // Shutting down would stop the dispatcher that the other tests use.
            void CountAndCancel(object sender, ShutdownRequestedEventArgs e)
            {
                requests++;
                e.Cancel = true;
            }
        }

        [Test]
        public void CancelledTryShutdownDoesNotExitAndDisposeIsIdempotent()
        {
            using var lifetime = new ConsoloniaLifetime();
            int requests = 0;
            int exits = 0;
            lifetime.ShutdownRequested += (_, e) =>
            {
                requests++;
                e.Cancel = true;
            };
            lifetime.Exit += (_, _) => exits++;

            bool result = lifetime.TryShutdown(7);
            lifetime.Dispose();
            lifetime.Dispose();

            Assert.That(result, Is.False);
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(exits, Is.EqualTo(0));
        }

        internal class PlatformEvents : IPlatformLifetimeEventsImpl
        {
            public event EventHandler<ShutdownRequestedEventArgs> ShutdownRequested;

            public void RequestShutdown()
            {
                ShutdownRequested?.Invoke(this, new ShutdownRequestedEventArgs());
            }
        }
    }
}