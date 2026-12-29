using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Consolonia.Controls;
using Consolonia.Core.Helpers.InputProcessing;
using Consolonia.Core.Text;
using Microsoft.Win32.SafeHandles;

namespace Consolonia.Core.Infrastructure
{
    /// <summary>
    ///     A console for any ANSI terminal, using only .NET and no native libraries.
    /// </summary>
    /// <remarks>
    ///     On Unix it reads the terminal's bytes itself. .NET still puts the terminal in raw mode, and restores it
    ///     on exit. Elsewhere it reads through <see cref="Console.ReadKey(bool)" />, which decodes some sequences
    ///     on its own and gets focus reports and the Kitty keyboard protocol wrong, so those stay off there.
    /// </remarks>
    public partial class AnsiConsole : ConsoleBase
    {
        private const int PollInterval = 10;
        private const uint SizeCheckInterval = 250;
        private const int DefaultEscDelay = 50;
        private const int StringTimeout = 500;

        /// <summary>Characters that arrive together are typed one by one below this length, and pasted from it.</summary>
        private const int MinPasteLength = 10;

        private static readonly bool IsUnix =
            OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsFreeBSD();

        private readonly byte[] _bytes = new byte[4096];

        // One more than the bytes: a read can complete a character that the previous one started.
        private readonly char[] _chars = new char[Encoding.UTF8.GetMaxCharCount(4096)];
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
        private readonly List<Action> _events = [];
        private readonly AnsiConsoleInput _input = new();

        // The Linux virtual console answers few queries and has no mouse reports.
        private readonly bool _isVirtualConsole = Environment.GetEnvironmentVariable("TERM") == "linux";

        private bool _kittyKeyboard;
        private RawInputModifiers _moveModifiers = RawInputModifiers.None;
        private bool _pixelMouse;
        private IDisposable _resizeSignal;
        private FileStream _stdin;

        public AnsiConsole() : base(new AnsiConsoleOutput())
        {
            _input.KeyInput += (key, character, modifiers, isDown) =>
                _events.Add(() => RaiseKeyPress(key, character, modifiers, isDown, Timestamp()));
            _input.TextInput += text => _events.Add(() => RaiseTyped(text));
            _input.Paste += text => _events.Add(() => RaiseTextInput(text, Timestamp()));
            _input.Mouse += (button, x, y, isRelease) => _events.Add(() => RaiseMouse(button, x, y, isRelease));
            _input.Focus += focused => _events.Add(() => RaiseFocusEvent(focused));

            // ReSharper disable once VirtualMemberCallInConstructor
            PrepareConsole();
        }

        /// <summary>
        ///     Asks the terminal for its device attributes, which every ANSI terminal answers. Returns false when
        ///     there is no answer in time, or no terminal to ask.
        /// </summary>
        public static bool IsSupported(int timeoutMs = 500)
        {
            try
            {
                if (Console.IsInputRedirected || Console.IsOutputRedirected)
                    return false;

                Console.Write(Esc.RequestDeviceAttributes);
                Console.Out.Flush();

                return IsDeviceAttributesAnswer(ReadUntil(IsDeviceAttributesAnswer, timeoutMs,
                    () => Console.KeyAvailable, ReadKeyCharacters));
            }
            catch (Exception e) when (e is PlatformNotSupportedException or InvalidOperationException or IOException)
            {
                return false;
            }
        }

        internal static bool IsDeviceAttributesAnswer(string response)
        {
            return DeviceAttributesAnswer().IsMatch(response);
        }

        // Keys typed during a probe can come before the answer.
        [GeneratedRegex(@"\x1B\[\?[\d;]*c", RegexOptions.CultureInvariant)]
        private static partial Regex DeviceAttributesAnswer();

        [GeneratedRegex(@"\x1B\[\?\d*u", RegexOptions.CultureInvariant)]
        private static partial Regex KittyKeyboardAnswer();

        [MethodImpl(MethodImplOptions.Synchronized)]
        public override void PrepareConsole()
        {
            base.PrepareConsole();
            if (IsUnix)
                OpenStdin();

            WriteText(Esc.EnableBracketedPasteMode);
            if (!_isVirtualConsole)
            {
                WriteText(Esc.EnableMouseButtons);
                WriteText(Esc.EnableMouseButtonAndMove);
                WriteText(Esc.EnableAllMouseEvents);
                WriteText(Esc.EnableExtendedMouseTracking);
                Capabilities |= ConsoleCapabilities.SupportsMouseButtons | ConsoleCapabilities.SupportsMouseMove |
                                ConsoleCapabilities.SupportsMouseCursor;
                if (TerminalSupportsPixelMouse)
                {
                    WriteText(Esc.EnableSgrPixelsMouse);
                    _pixelMouse = true;
                    Capabilities |= ConsoleCapabilities.SupportsPixelMouse;
                }

                TryToSupportPointerShapes(ReadUntilDeviceAttributes);

                if (IsUnix)
                {
                    WriteText(Esc.EnableFocusReports);
                    TryToSupportKittyKeyboard();
                }
            }

            Flush();
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public override void RestoreConsole()
        {
            _resizeSignal?.Dispose();
            _resizeSignal = null;

            if (_kittyKeyboard)
                WriteText(Esc.DisableKittyKeyboard);
            if (_pixelMouse)
                WriteText(Esc.DisableSgrPixelsMouse);
            if (SupportedPointerShapes.Count > 0)
                WriteText(Esc.ResetPointerShape);
            if (!_isVirtualConsole)
            {
                if (IsUnix)
                    WriteText(Esc.DisableFocusReports);
                WriteText(Esc.DisableExtendedMouseTracking);
                WriteText(Esc.DisableAllMouseEvents);
                WriteText(Esc.DisableMouseButtonAndMove);
                WriteText(Esc.DisableMouseButtons);
            }

            WriteText(Esc.DisableBracketedPasteMode);
            base.RestoreConsole();
        }

        public override void StartInputLoop()
        {
            // The platform analyzer cannot see that IsUnix excludes Windows (CA1416).
            if (IsUnix && !OperatingSystem.IsWindows())
            {
                _resizeSignal = PosixSignalRegistration.Create(PosixSignal.SIGWINCH,
                    _ =>
                    {
                        Task unused = DispatchInputAsync(() => CheckSize());
                    });
                // A resize before this point had no handler.
                CheckSize();
            }
            else
            {
                StartSizeCheckTimerAsync(SizeCheckInterval);
            }

            Task.Run(RunInputLoop);
        }

        private void RunInputLoop()
        {
            int escDelay = int.TryParse(Environment.GetEnvironmentVariable("ESCDELAY"), out int fromEnvironment)
                ? fromEnvironment
                : ConsoloniaPlatform.Settings?.EscDelay ?? DefaultEscDelay;
            long lastInput = 0;
            long? stringStart = null;

            while (!Disposed)
                try
                {
                    WaitPauseTaskIfNecessary();

                    if (Console.KeyAvailable)
                    {
                        if (!ReadInput())
                            return;
                        lastInput = Environment.TickCount64;
                    }
                    else if (_input.IsAmbiguous && Environment.TickCount64 - lastInput >= escDelay)
                    {
                        _input.Flush();
                    }
                    else
                    {
                        Thread.Sleep(PollInterval);
                    }

                    // Counted from its start, so that typing on does not prolong it.
                    if (!_input.IsInString)
                        stringStart = null;
                    else if (Environment.TickCount64 - (stringStart ??= Environment.TickCount64) >= StringTimeout)
                        _input.DropString();

                    bool isDispatcherRunning = DispatchEvents(_events, DispatchInputAsyncWait, exception =>
                        Dispatcher.UIThread.Post(
                            () => throw new ConsoloniaException("Exception in input processing loop", exception),
                            DispatcherPriority.MaxValue));
                    if (!isDispatcherRunning)
                        return;
                }
                catch (Exception exception)
                {
                    Dispatcher.UIThread.Post(
                        () => throw new ConsoloniaException("Exception in input loop", exception),
                        DispatcherPriority.MaxValue);
                    return;
                }
        }

        /// <summary>Reads and decodes what has arrived. Returns false at the end of the input.</summary>
        private bool ReadInput()
        {
            if (!IsUnix)
            {
                var keys = new List<ConsoleKeyInfo>();
                while (Console.KeyAvailable)
                    keys.Add(Console.ReadKey(true));
                _input.DecodeKeys(keys);
                return true;
            }

            string text = ReadBytes();
            _input.Decode(text);
            return text != null;
        }

        /// <summary>Returns null at the end of the input.</summary>
        private string ReadBytes()
        {
            int count = _stdin.Read(_bytes, 0, _bytes.Length);
            return count == 0 ? null : new string(_chars, 0, _decoder.GetChars(_bytes, 0, count, _chars, 0));
        }

        /// <summary>Runs the events and clears the list. Returns false once the dispatcher has shut down.</summary>
        internal static bool DispatchEvents(List<Action> events, Action<Action> dispatch, Action<Exception> report)
        {
            bool isDispatcherRunning = true;
            int next = 0;
            int first = -1;
            // Go on after an event that threw, but do not retry when none ran: that would never end.
            while (next > first && next < events.Count)
            {
                first = next;
                try
                {
                    dispatch(() =>
                    {
                        while (next < events.Count)
                            events[next++]();
                    });
                }
                catch (TargetInvocationException exception) when (IsDispatcherException(exception))
                {
                    // The dispatcher has already seen the original exception. Keep processing input.
                }
                catch (OperationCanceledException) when (next == first)
                {
                    isDispatcherRunning = false;
                }
#pragma warning disable CA1031 // passed on to report
                catch (Exception exception)
#pragma warning restore CA1031
                {
                    report(exception);
                }
            }

            events.Clear();
            return isDispatcherRunning;
        }

        private static bool IsDispatcherException(Exception exception)
        {
            return exception.Data.Contains(GetDispatcherExceptionDataKey(null));
        }

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "ExceptionDataKey")]
        private static extern ref object GetDispatcherExceptionDataKey(Dispatcher dispatcher);

        internal void RaiseTyped(string text)
        {
            // One key cannot carry these characters: surrogates, and the private use area of icon fonts.
            bool needsText = text.Any(c => c is >= '\uD800' and <= '\uF8FF');
            if (needsText || text.Length >= MinPasteLength)
            {
                CanBeHandledEventArgs canBeHandled = new();
                RaiseTextInput(text, Timestamp(), canBeHandled);
                if (needsText || canBeHandled.Handled)
                    return;
            }

            foreach (char c in text)
            {
                (Key key, char character, RawInputModifiers modifiers, _) =
                    VtInputDecoding.DecodeCsiKey((c, 1, 1, 'u', 0));
                RaiseKeyPress(key, character, modifiers, true, Timestamp());
                RaiseKeyPress(key, character, modifiers, false, Timestamp());
            }
        }

        private void RaiseMouse(int button, int x, int y, bool isRelease)
        {
            Point cell = _pixelMouse ? PixelToCell(x, y) : new Point(x - 1, y - 1);
            (RawPointerEventType type, Point point, Vector? wheelDelta, RawInputModifiers modifiers) =
                VtInputDecoding.DecodeSgrMouse(button, isRelease, cell, ref _moveModifiers);
            RaiseMouseEvent(type, point, wheelDelta, modifiers);
        }

        private void TryToSupportKittyKeyboard()
        {
            WriteText(Esc.QueryKittyKeyboardFlags);
            WriteText(Esc.RequestDeviceAttributes); // sentinel: every terminal answers it
            Flush();
            if (!KittyKeyboardAnswer().IsMatch(ReadUntilDeviceAttributes()))
                return;

            WriteText(Esc.EnableKittyKeyboard);
            _kittyKeyboard = true;
            _input.ReportsKeyReleases = true;
            Capabilities |= ConsoleCapabilities.SupportsAltSolo;
        }

        internal virtual void OpenStdin()
        {
            // .NET may have read ahead while it waited for the cursor position.
            ReadKeyCharacters();
            _stdin ??= new FileStream(new SafeFileHandle(0, false), FileAccess.Read, 0);
        }

        internal virtual string ReadUntilDeviceAttributes()
        {
            return ReadUntil(IsDeviceAttributesAnswer, 500, () => Console.KeyAvailable,
                IsUnix ? ReadBytes : ReadKeyCharacters);
        }

        private static string ReadKeyCharacters()
        {
            var text = new StringBuilder();
            while (Console.KeyAvailable)
                text.Append(Console.ReadKey(true).KeyChar);
            return text.ToString();
        }

        private static ulong Timestamp()
        {
            return (ulong)Environment.TickCount64;
        }
    }
}