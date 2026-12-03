using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Rendering;
using Avalonia.Threading;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

namespace Consolonia.NUnit
{
    [NonParallelizable /*todo: switch to semaphore like https://stackoverflow.com/a/6427425/2362847 to allow other tests to execute in parallel*/]
    public abstract class ConsoloniaAppTestBase<TApp>
        where TApp : Application, new()
    {
        private readonly PixelBufferSize _size;
        private TaskCompletionSource _disposeTaskCompletionSource;
        private ConsoloniaLifetime _lifetime;
        private IRenderTimer _renderTimer;
        private IDisposable _scope;

        protected ConsoloniaAppTestBase(PixelBufferSize size)
        {
            _size = size;
        }

#pragma warning disable CA1819 // todo: provide a solution
        protected string[] Args { get; init; }
#pragma warning restore CA1819

        protected UnitTestConsole UITest { get; private set; }

        private static void ResetDispatcherForUnitTests()
        {
            MethodInfo method = typeof(Dispatcher).GetMethod("ResetForUnitTests",
                BindingFlags.Static | BindingFlags.NonPublic);
            method!.Invoke(null, null);
        }

        // The render timer's thread outlives the app and reads Dispatcher.UIThread on every tick. After the
        // next SetUpApp resets the dispatcher, a tick that reaches it before the app thread does makes that
        // thread the UI thread, and the app then fails to start (see
        // https://github.com/Consolonia/Consolonia/issues/740). Replacing the callback with one that
        // clears itself waits out a tick that is in flight and leaves nothing ticking. The wait continues
        // until that callback runs, or until a CancellationToken given to TearDownApp or StopRenderTimer
        // is cancelled; with no token it waits until the timer stops. The render loop normally sets Tick
        // under its own lock; the windows are gone by now, so it is not expected to set it at the same
        // moment. This relies on the default SleepLoopRenderTimer, which runs one tick at a time on its
        // own thread and starts again when given a callback; a timer that does not leaves TearDownApp
        // waiting. A re-arm by the old render loop after the callback has run is not detected here.
        private bool StopRenderTimer(CancellationToken cancellationToken = default)
        {
            IRenderTimer timer = _renderTimer;
            _renderTimer = null;
            if (timer == null)
                return true;

            var stopped = new ManualResetEventSlim();
            timer.Tick = _ =>
            {
                timer.Tick = null;
                stopped.Set();
            };
            stopped.Wait(cancellationToken);
            return true;
        }

        protected virtual AppBuilder CreateAppBuilder()
        {
            return AppBuilder.Configure<TApp>()
                .UseConsole(UITest)
                .UseConsolonia()
                .UseConsoleColorMode(new RgbConsoleColorMode())
                .With<IPlatformSettings>(new ConsoloniaPlatformSettings
                {
                    UnsafeInput = false,
                    UnsafeRendering = false
                })
                .LogToException();
        }

        [SetUp]
        public async Task SetUpApp()
        {
            UITest = new UnitTestConsole(_size);
            var setupTaskSource = new TaskCompletionSource();

            AppThreadQueue.Add(() =>
            {
                _disposeTaskCompletionSource = new TaskCompletionSource();

                ResetDispatcherForUnitTests();
                // The thread keeps the previous app's AvaloniaSynchronizationContext, which Avalonia
                // does not replace and which posts to the dispatcher that was just shut down.
                SynchronizationContext.SetSynchronizationContext(null);

                _scope = AvaloniaLocator.EnterScope();
                _lifetime = ApplicationStartup.CreateLifetime(CreateAppBuilder(), Args);
                UITest.SetupLifetime(_lifetime);
                _renderTimer = AvaloniaLocator.Current.GetService<IRenderTimer>();
                setupTaskSource.SetResult();
                _lifetime.Start(Args);

                // Resetting static of AppBuilderBase so AppBuilder.Configure<TApp>() can be called again
                // by the next test.
                typeof(AppBuilder).GetField("s_setupWasAlreadyCalled",
                        BindingFlags.Static | BindingFlags.NonPublic)!
                    .SetValue(null, false);
                _disposeTaskCompletionSource.SetResult();
            });

            await setupTaskSource.Task.ConfigureAwait(true);

            // Waiting Main Window To appear
            CancellationToken cancellationToken = new CancellationTokenSource(60000 /*todo: magic number*/).Token;
            await Task.Run(async () =>
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    bool windowFound = await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        Window mainWindow = _lifetime?.MainWindow;
                        return mainWindow != null;
                    });
                    if (windowFound)
                        return;
                }
            }, cancellationToken).ConfigureAwait(true);

            // Waiting all jobs to finish
            await UITest.WaitRendered().ConfigureAwait(true);
        }

        [TearDown]
        public Task TearDownApp()
        {
            return TearDownApp(CancellationToken.None);
        }

        // NUnit 3 does not allow parameters on [TearDown] and has no TestContext cancellation
        // token, so the wait is cancellable through this overload instead.
        public async Task TearDownApp(CancellationToken cancellationToken)
        {
            // The test may have already torn the app down; NUnit still calls this afterwards.
            if (_lifetime == null)
                return;

            ConsoloniaLifetime lifetime = _lifetime;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                lifetime.Shutdown();
                lifetime.Dispose();
            }).GetTask().ConfigureAwait(true);

            _lifetime = null;

            await _disposeTaskCompletionSource.Task.ConfigureAwait(true);
            _disposeTaskCompletionSource = null;

            bool renderTimerStopped;
            try
            {
                renderTimerStopped = StopRenderTimer(cancellationToken);
            }
            finally
            {
                _scope.Dispose();
                _scope = null;

                UITest.Dispose();
                UITest = null;
            }

            Assert.That(renderTimerStopped, Is.True,
                "the render timer did not stop, so it can still take the UI dispatcher from the next app");
        }

        // Claude:
        // ReSharper disable StaticMemberInGenericType
        // A single dedicated (background) thread is reused for every test of a given TApp, and only the
        // Application/Dispatcher C# objects running on top of it are recreated per test. Avalonia's
        // Dispatcher.UIThread is a process wide singleton bound to whichever physical thread first touches
        // it, and once shut down it cannot be reused on a *different* thread, so we can't just spin up a
        // brand-new ThreadPool thread for every test (see https://github.com/Consolonia/Consolonia/issues/679).
        // This mirrors how Avalonia's own HeadlessUnitTestSession keeps one persistent dispatcher thread
        // for the whole test session.
        private static readonly BlockingCollection<Action> AppThreadQueue = new();

        static ConsoloniaAppTestBase()
        {
            var thread = new Thread(() =>
            {
                foreach (Action action in AppThreadQueue.GetConsumingEnumerable()) action();
            })
            {
                IsBackground = true,
                Name = $"{nameof(ConsoloniaAppTestBase<TApp>)}<{typeof(TApp).Name}> UI Thread"
            };
            thread.Start();
        }
        // ReSharper restore StaticMemberInGenericType
    }
}