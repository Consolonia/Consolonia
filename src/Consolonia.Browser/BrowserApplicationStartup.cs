using System;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input.Platform;
using Avalonia.Rendering;
using Avalonia.Threading;
using Consolonia.Browser;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;

// ReSharper disable CheckNamespace
namespace Consolonia
{
    public static class BrowserApplicationStartup
    {
        /// <summary>
        ///     Starts the application on the page's xterm.js terminal and returns once its main window is shown,
        ///     leaving the browser's event loop to run it. Call it last, after <c>UseConsolonia()</c>, instead
        ///     of <c>StartWithConsoleLifetime</c>.
        /// </summary>
        /// <remarks>
        ///     Before .NET starts, the page must register the terminal and its fit addon as
        ///     <c>globalThis.consolonia = { terminal, fitAddon }</c>. The console uses 24-bit color and copies
        ///     to the clipboard with OSC 52, which xterm.js's clipboard addon passes to the browser.
        /// </remarks>
        [SupportedOSPlatform("browser")]
        public static async Task<ConsoloniaLifetime> StartBrowserConsoleAsync(this AppBuilder builder,
            params string[] args)
        {
            ArgumentNullException.ThrowIfNull(builder);
            args ??= [];

            await BrowserInterop.ImportAsync().ConfigureAwait(false);

            var console = new BrowserConsole();
            builder.UseConsole(console)
                .UseConsoleColorMode(new RgbConsoleColorMode())
                .With(CreateClipboard(new Osc52Clipboard()))
                .UseWindowingSubsystem(() =>
                {
                    new ConsoloniaPlatform().Initialize();

                    // ConsoloniaPlatform's render timer needs a thread of its own, and Avalonia's default
                    // dispatcher blocks in a loop of its own. These two run on the browser's event loop.
                    var renderTimer = new BrowserRenderTimer(30);
                    AvaloniaLocator.CurrentMutable
                        .Bind<IRenderTimer>().ToConstant(renderTimer)
                        .Bind<IRenderLoop>().ToConstant(RenderLoop.FromTimer(renderTimer));
                    Dispatcher.InitializeUIThreadDispatcher(new BrowserDispatcherImpl());
                }, nameof(BrowserConsole));

            ConsoloniaLifetime lifetime = ApplicationStartup.CreateLifetime(builder, args);
            lifetime.Exit += (_, _) => lifetime.Dispose();

            lifetime.SetupCore(args);
            lifetime.MainWindow.Show();
            console.StartInputLoop();

            return lifetime;
        }

        private static IClipboard CreateClipboard(IClipboardImpl clipboardImpl)
        {
            // The constant name lets the trimmer preserve Avalonia's clipboard constructor.
            var clipboardType = Type.GetType("Avalonia.Input.Platform.Clipboard, Avalonia.Base", true)!;
            return (IClipboard)Activator.CreateInstance(clipboardType, clipboardImpl)!;
        }
    }
}
