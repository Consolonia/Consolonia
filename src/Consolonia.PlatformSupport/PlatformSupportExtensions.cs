using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Drawing.PixelBufferImplementation.EgaConsoleColor;
using Consolonia.Core.Dummy;
using Consolonia.Core.Infrastructure;
using Consolonia.PlatformSupport;
using Consolonia.PlatformSupport.Clipboard;
using jinek.X11;
using X11Clipboard = Consolonia.PlatformSupport.Clipboard.X11Clipboard;

// ReSharper disable CheckNamespace
#pragma warning disable IDE0161
#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Consolonia
#pragma warning restore IDE0130 // Namespace does not match folder structure
#pragma warning restore IDE0161
{
    public static class PlatformSupportExtensions
    {
        public static AppBuilder UseAutoDetectedConsole(this AppBuilder builder)
        {
            if (Design.IsDesignMode)
                // in design mode we can't use any console operations at all, so we use a dummy IConsole.
                return builder.UseConsole(new DummyConsole());

            // OperatingSystem.IsWindows() rather than Environment.OSVersion: trimming and NativeAOT drop the Windows
            // console (and its dependencies) when publishing for another OS.
            IConsole console;
            if (OperatingSystem.IsWindows())
                console = new Win32Console(Console.IsOutputRedirected || IsPseudoConsole()
                    ? new AnsiConsoleOutput()
                    : new WindowsLegacyConsoleOutput());
            else if (Environment.OSVersion.Platform is PlatformID.Unix or PlatformID.MacOSX)
                console = new CursesConsole();
            else if (AnsiConsole.IsSupported())
                console = new AnsiConsole();
            else
                console = new DefaultNetConsole();

            return builder.UseConsole(console)
                .UseAutoDetectClipboard()
                .UseAutoDetectConsoleColorMode();
        }


        /// <summary>Provides cut, copy, and paste support for the OS clipboard.</summary>
        /// <remarks>
        ///     <para>On Windows, we use the Avalonia Windows Clipboard .</para>
        ///     <para>
        ///         On Linux, when not running under Windows Subsystem for Linux (WSL), we use X11Clipboard to call X11 PInvoke
        ///         calls.
        ///     </para>
        ///     <para>
        ///         On Linux, when running under Windows Subsystem for Linux (WSL), we use WslClipboard class launches
        ///         Windows' powershell.exe via WSL interop and uses the "Set-Clipboard" and "Get-Clipboard" Powershell CmdLets.
        ///     </para>
        ///     <para>
        ///         On the Mac, we use MacClipboard class which uses the MacOS X pbcopy and pbpaste command line tools and
        ///         the Mac clipboard APIs vai P/Invoke.
        ///     </para>
        ///     <para>
        ///         Over SSH on the Mac or on Linux without X11 forwarding, and when no OS clipboard is reachable, we use
        ///         Osc52Clipboard, which asks the terminal to copy the text to the clipboard of the machine it runs on.
        ///     </para>
        /// </remarks>
        public static AppBuilder UseAutoDetectClipboard(this AppBuilder builder)
        {
            IClipboardImpl clipboardImpl = null;

            if (OperatingSystem.IsWindows())
            {
                clipboardImpl = new Win32Clipboard();
            }
            else if (OperatingSystem.IsMacOS())
            {
                // Over SSH, pbcopy and pbpaste reach the clipboard of the remote Mac, not the user's.
                clipboardImpl = IsSshSession(Environment.GetEnvironmentVariable)
                    ? CreateTerminalClipboard(Environment.GetEnvironmentVariable)
                    : new MacClipboard();
            }
            else if (OperatingSystem.IsLinux())
            {
                if (IsWslPlatform())
                    clipboardImpl = new WslClipboard();
                else if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
                    try
                    {
                        clipboardImpl = new X11Clipboard();
                    }
                    catch (X11ClipboardException)
                    {
                    }
                else if (IsSshSession(Environment.GetEnvironmentVariable))
                    clipboardImpl = CreateTerminalClipboard(Environment.GetEnvironmentVariable);

                if (clipboardImpl == null)
                    try
                    {
                        // alternatively use xclip CLI tool
                        clipboardImpl = new XClipClipboard();
                    }
                    catch (NotSupportedException)
                    {
                        clipboardImpl = CreateTerminalClipboard(Environment.GetEnvironmentVariable);
                    }
            }
            else
            {
                clipboardImpl = CreateTerminalClipboard(Environment.GetEnvironmentVariable);
            }

            return builder.UseClipboard(clipboardImpl);
        }

        public static AppBuilder UseClipboard(this AppBuilder builder, IClipboardImpl clipboardImpl)
        {
            ArgumentNullException.ThrowIfNull(clipboardImpl);
            return builder.With(CreateClipboard(clipboardImpl));
        }

        internal static IClipboard CreateClipboard(IClipboardImpl clipboardImpl)
        {
            // The constant name lets the trimmer preserve Avalonia's clipboard constructor.
            var clipboardType = Type.GetType("Avalonia.Input.Platform.Clipboard, Avalonia.Base", true)!;
            return (IClipboard)Activator.CreateInstance(clipboardType, clipboardImpl)!;
        }

        public static bool IsWslPlatform()
        {
            return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WSL_DISTRO_NAME"));
        }

        internal static bool IsSshSession(Func<string, string> getEnvironmentVariable)
        {
            return !string.IsNullOrEmpty(getEnvironmentVariable("SSH_TTY")) ||
                   !string.IsNullOrEmpty(getEnvironmentVariable("SSH_CONNECTION"));
        }

        internal static ConsoleClipboard CreateTerminalClipboard(Func<string, string> getEnvironmentVariable)
        {
            // The Linux virtual console has no clipboard to copy to, and older kernels print OSC 52 as text.
            return getEnvironmentVariable("TERM") == "linux"
                ? new ConsoleClipboard()
                : new Osc52Clipboard();
        }

        public static AppBuilder UseAutoDetectConsoleColorMode(this AppBuilder builder)
        {
            IConsoleColorMode result;
            if (Design.IsDesignMode)
                result = new RgbConsoleColorMode();
            else if (OperatingSystem.IsWindows())
                result = Console.IsOutputRedirected || IsPseudoConsole()
                    ? new RgbConsoleColorMode()
                    : new EgaConsoleColorMode(true);
            else
                switch (Environment.OSVersion.Platform)
                {
                    case PlatformID.MacOSX:
                        result = new RgbConsoleColorMode();
                        break;
                    case PlatformID.Unix:
                        if (Environment.GetEnvironmentVariable("COLORTERM") is "truecolor" or "24bit")
                        {
                            result = new RgbConsoleColorMode();
                            break;
                        }

                        string term = Environment.GetEnvironmentVariable("TERM");
                        result = term switch
                        {
                            "linux" => new EgaConsoleColorMode(false),
                            "xterm-direct" or "xterm-color" => new EgaConsoleColorMode(true),
                            "xterm-256color" or "screen-256color" or "tmux-256color" => new RgbConsoleColorMode(),
                            _ => new EgaConsoleColorMode(
                                false) // for example "xterm" which is set by Far2l ran from tty
                        };
                        break;
                    default:
                        // The console is registered only when the builder is set up.
                        var colorMode = new Lazy<IConsoleColorMode>(() =>
                            GetFallbackColorMode(AvaloniaLocator.Current.GetService<IConsole>()));
                        return builder.With(() => colorMode.Value);
                }

            return builder.UseConsoleColorMode(result);
        }

        /// <summary>The color mode on a platform that is neither Windows nor Unix, such as a browser.</summary>
        internal static IConsoleColorMode GetFallbackColorMode(IConsole console)
        {
            return console is AnsiConsole ? new RgbConsoleColorMode() : new EgaConsoleColorMode(true);
        }

        /// <summary>
        ///     True when the console is a ConPTY pseudoconsole -- Windows Terminal, VS Code, WezTerm, an
        ///     OpenSSH session -- rather than the legacy console host.
        /// </summary>
        private static bool IsPseudoConsole()
        {
            try
            {
                IntPtr window = GetConsoleWindow();
                if (window == IntPtr.Zero)
                    return false;

                char[] className = new char[64];
                int length = GetClassName(window, className, className.Length);
                return new string(className, 0, Math.Max(length, 0)) == "PseudoConsoleWindow";
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        }

#pragma warning disable CA5392 // Use DefaultDllImportSearchPaths attribute for P/Invokes
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, [Out] char[] lpClassName, int nMaxCount);
#pragma warning restore CA5392
    }
}