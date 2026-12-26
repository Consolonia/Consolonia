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