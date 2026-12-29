using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Platform;
using Avalonia.Threading;
using Consolonia.Core.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.NUnit;
using NUnit.Framework;

namespace Consolonia.Gallery.Tests
{
    [TestFixture]
    internal class LifetimeTests() : ConsoloniaAppTestBase<LifetimeTests.LifetimeApp>(new PixelBufferSize(20, 5))
    {
        private readonly PlatformEvents _platformEvents = new();

        protected override AppBuilder CreateAppBuilder()
        {
            return base.CreateAppBuilder().With<IPlatformLifetimeEventsImpl>(_platformEvents);
        }

        [Test]
        public async Task TemplatesOfTheAppGoBeforeTheDefaultOne()
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Window window = ((ConsoloniaLifetime)Application.Current!.ApplicationLifetime!).MainWindow!;
                Assert.That(window.FindDataTemplate(5)!.Build(5), Is.TypeOf<TextBlock>());
                Assert.That(window.FindDataTemplate("text")!.Build("text"), Is.TypeOf<ConsoloniaAccessText>());
            });
        }

        [Test]
        public async Task ExitIsRaisedOnce()
        {
            int exits = 0;
            ((ConsoloniaLifetime)Application.Current!.ApplicationLifetime!).Exit += (_, _) =>
            {
                exits++;
                if (exits == 1)
                    _platformEvents.RequestShutdown();
            };

            // Also disposes the main window, which closes it.
            await TearDownApp();

            Assert.That(exits, Is.EqualTo(1));
        }

        [Test]
        public async Task ShutdownBeforeStartDisposesAndStartReturns()
        {
            var notStarted = new DisposableLifetime();
            bool isDisposed = false;
            int exitCode = 0;
            // Shutting down stops the dispatcher, so do it while the app shuts down.
            ((ConsoloniaLifetime)Application.Current!.ApplicationLifetime!).Exit += (_, _) =>
            {
                notStarted.Shutdown(3);
                isDisposed = notStarted.IsDisposed;
                exitCode = notStarted.Start([]);
                Environment.ExitCode = 0;
            };

            await TearDownApp();

            Assert.That(isDisposed);
            Assert.That(exitCode, Is.EqualTo(3));
        }

        [Test]
        public async Task ShutdownDuringStartupDefersDisposeAndSkipsMainLoop()
        {
            var lifetime = new DisposableLifetime();
            bool tryShutdownResult = false;
            bool disposedInsideStartup = true;
            int startupCount = 0;
            int exitCount = 0;
            int receivedExitCode = 0;
            int startExitCode = 0;
            int environmentExitCode = 0;

            lifetime.Startup += (_, _) =>
            {
                startupCount++;
                tryShutdownResult = lifetime.TryShutdown(5);
                disposedInsideStartup = lifetime.IsDisposed;
            };
            lifetime.Exit += (_, args) =>
            {
                exitCount++;
                receivedExitCode = args.ApplicationExitCode;
                args.ApplicationExitCode = 9;
            };

            await RunDuringTearDown(() =>
            {
                startExitCode = lifetime.Start([]);
                environmentExitCode = Environment.ExitCode;
            });

            Assert.Multiple(() =>
            {
                Assert.That(tryShutdownResult, Is.True);
                Assert.That(disposedInsideStartup, Is.False);
                Assert.That(lifetime.IsDisposed, Is.True);
                Assert.That(startupCount, Is.EqualTo(1));
                Assert.That(exitCount, Is.EqualTo(1));
                Assert.That(receivedExitCode, Is.EqualTo(5));
                Assert.That(startExitCode, Is.EqualTo(9));
                Assert.That(environmentExitCode, Is.EqualTo(9));
            });
        }

        [Test]
        public async Task CancelledTryShutdownAllowsSubsequentShutdownAndPreservesExitCode()
        {
            var lifetime = new DisposableLifetime();
            int requests = 0;
            int startupCount = 0;
            int exitCount = 0;
            int receivedExitCode = 0;
            bool firstResult = true;
            bool secondResult = false;
            bool disposedAfterCancel = true;
            bool disposedAfterShutdown = false;
            int startExitCode = 0;
            int environmentExitCode = 0;

            lifetime.ShutdownRequested += (_, e) =>
            {
                requests++;
                if (requests == 1)
                    e.Cancel = true;
            };
            lifetime.Startup += (_, _) => startupCount++;
            lifetime.Exit += (_, args) =>
            {
                exitCount++;
                receivedExitCode = args.ApplicationExitCode;
                args.ApplicationExitCode = 8;
            };

            await RunDuringTearDown(() =>
            {
                firstResult = lifetime.TryShutdown(2);
                disposedAfterCancel = lifetime.IsDisposed;
                secondResult = lifetime.TryShutdown(4);
                disposedAfterShutdown = lifetime.IsDisposed;
                startExitCode = lifetime.Start([]);
                environmentExitCode = Environment.ExitCode;
            });

            Assert.Multiple(() =>
            {
                Assert.That(firstResult, Is.False);
                Assert.That(disposedAfterCancel, Is.False);
                Assert.That(secondResult, Is.True);
                Assert.That(disposedAfterShutdown, Is.True);
                Assert.That(requests, Is.EqualTo(2));
                Assert.That(startupCount, Is.EqualTo(0));
                Assert.That(exitCount, Is.EqualTo(1));
                Assert.That(receivedExitCode, Is.EqualTo(4));
                Assert.That(startExitCode, Is.EqualTo(8));
                Assert.That(environmentExitCode, Is.EqualTo(8));
            });
        }

        [Test]
        public async Task TryShutdownDuringExitThrowsAndStillCompletesShutdown()
        {
            var lifetime = new DisposableLifetime();
            int startupCount = 0;
            InvalidOperationException thrown = null;
            int startExitCode = 0;

            lifetime.Startup += (_, _) => startupCount++;
            lifetime.Exit += (_, _) =>
            {
                thrown = Assert.Throws<InvalidOperationException>(() => lifetime.TryShutdown(2));
            };

            await RunDuringTearDown(() =>
            {
                lifetime.Shutdown(4);
                startExitCode = lifetime.Start([]);
            });

            Assert.Multiple(() =>
            {
                Assert.That(thrown, Is.Not.Null);
                Assert.That(thrown.Message, Is.EqualTo("Application is already shutting down."));
                Assert.That(lifetime.IsDisposed, Is.True);
                Assert.That(startupCount, Is.EqualTo(0));
                Assert.That(startExitCode, Is.EqualTo(4));
            });
        }

        private async Task RunDuringTearDown(Action action)
        {
            ((ConsoloniaLifetime)Application.Current!.ApplicationLifetime!).Exit += (_, _) =>
            {
                int previousExitCode = Environment.ExitCode;
                try
                {
                    action();
                }
                finally
                {
                    Environment.ExitCode = previousExitCode;
                }
            };

            await TearDownApp();
        }

        [Test]
        public async Task StartRaisesStartupOnce()
        {
            await UITest.AssertHasText("Started");
            var app = (LifetimeApp)Application.Current!;
            Assert.That(app.StartupCount, Is.EqualTo(1));
        }

        internal class LifetimeApp : Application
        {
            public int StartupCount { get; private set; }

            public override void OnFrameworkInitializationCompleted()
            {
                var lifetime = (ConsoloniaLifetime)ApplicationLifetime!;
                lifetime.MainWindow = new Window { Content = new TextBlock { Text = "Started" } };
                DataTemplates.Add(new FuncDataTemplate<int>((_, _) => new TextBlock()));
                lifetime.Startup += (_, _) => StartupCount++;
                base.OnFrameworkInitializationCompleted();
            }
        }

        private class DisposableLifetime : ConsoloniaLifetime
        {
            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                IsDisposed = true;
            }
        }

        private class PlatformEvents : IPlatformLifetimeEventsImpl
        {
            public event EventHandler<ShutdownRequestedEventArgs> ShutdownRequested;

            public void RequestShutdown()
            {
                ShutdownRequested?.Invoke(this, new ShutdownRequestedEventArgs());
            }
        }
    }
}