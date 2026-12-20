using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Helpers.InputProcessing;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.Text;

namespace Consolonia.Browser
{
    /// <summary>
    ///     A console on an xterm.js terminal in the page. Output is written once per frame; input arrives as
    ///     xterm.js <c>onData</c> strings and goes through the same VT matchers the Unix console uses.
    /// </summary>
    [SupportedOSPlatform("browser")]
    internal sealed class BrowserConsole : ConsoleBase
    {
        private const string Escape = "\u001b";

        private const string EnableInputModes =
            Esc.EnableMouseButtons + Esc.EnableMouseButtonAndMove + Esc.EnableAllMouseEvents +
            Esc.EnableExtendedMouseTracking + EnableFocusEvents + Esc.EnableBracketedPasteMode;

        private const string DisableInputModes =
            Esc.DisableBracketedPasteMode + DisableFocusEvents + Esc.DisableExtendedMouseTracking +
            Esc.DisableAllMouseEvents + Esc.DisableMouseButtonAndMove + Esc.DisableMouseButtons;

        private const string EnableFocusEvents = "\u001b[?1004h";
        private const string DisableFocusEvents = "\u001b[?1004l";

        // xterm.js draws the mouse pointer (the browser's own) and reports moves (mode 1003)
        private const ConsoleCapabilities XtermCapabilities = ConsoleCapabilities.SupportsMouseCursor;

        private static readonly (string, Key)[] Ss3Keys =
        [
            // F1-F4, and the cursor keys in application cursor mode
            (Escape + "OP", Key.F1),
            (Escape + "OQ", Key.F2),
            (Escape + "OR", Key.F3),
            (Escape + "OS", Key.F4),
            (Escape + "OA", Key.Up),
            (Escape + "OB", Key.Down),
            (Escape + "OC", Key.Right),
            (Escape + "OD", Key.Left),
            (Escape + "OH", Key.Home),
            (Escape + "OF", Key.End)
        ];

        private readonly InputProcessor<Rune> _inputProcessor;
        private readonly XtermConsoleOutput _output;
        private RawInputModifiers _moveModifiers = RawInputModifiers.None;

        public BrowserConsole() : this(new XtermConsoleOutput())
        {
        }

        private BrowserConsole(XtermConsoleOutput output) : base(output)
        {
            _output = output;
            SupportedPointerShapes = new HashSet<string>(PointerShapes.Used);
            _inputProcessor = new InputProcessor<Rune>(CreateMatchers());
            PrepareConsole();
        }

        public override void PrepareConsole()
        {
            BrowserInterop.FitTerminal();
            var size = new PixelBufferSize((ushort)BrowserInterop.GetCols(), (ushort)BrowserInterop.GetRows());

            ConsoleCapabilities capabilities = XtermCapabilities;
            if (BrowserInterop.SupportsSixel())
                capabilities |= ConsoleCapabilities.SupportsSixel;

            (int cellWidth, int cellHeight) = GetConsoleCellSize();
            _output.Initialize(size, capabilities, cellWidth, cellHeight);
            Size = size;
            Capabilities = capabilities;

            WriteText(EnableInputModes);
            Flush();
        }

        public override void RestoreConsole()
        {
            WriteText(DisableInputModes);
            base.RestoreConsole();
        }

        public override void StartInputLoop()
        {
            BrowserInterop.Attach(OnData, OnResize);
        }

        // Pausing hands the terminal to another program, and there is none in a browser. Honouring it would
        // also block every write on the pause task, which single-threaded WebAssembly cannot do.
        public override void PauseIO(Task task)
        {
        }

        public override void SetPointerShape(string shape)
        {
            BrowserInterop.SetPointerShape(shape);
        }

        // Rounded down, so a sixel image sized in whole pixels per cell never spills into the next cell.
        protected override (int CellWidth, int CellHeight) GetConsoleCellSize()
        {
            int width = (int)BrowserInterop.GetCellWidth();
            int height = (int)BrowserInterop.GetCellHeight();
            return width > 0 && height > 0
                ? (width, height)
                : (DefaultCellPixelSize.Width, DefaultCellPixelSize.Height);
        }

        // There is no synchronous way to read a reply from xterm.js, and nothing needs one.
        protected override string RequestAnsiResponse(string request, char terminator, int timeoutMs)
        {
            return string.Empty;
        }

        private void OnData(string data)
        {
            Dispatcher.UIThread.Post(() => ProcessInput(data), DispatcherPriority.Input);
        }

        private void OnResize(int cols, int rows)
        {
            Dispatcher.UIThread.Post(() => Size = new PixelBufferSize((ushort)cols, (ushort)rows),
                DispatcherPriority.Input);
        }

        private void ProcessInput(string data)
        {
            if (Disposed)
                return;

            // xterm.js sends each key press as one string, so a string that is just ESC is the Esc key and
            // not the start of a sequence still to come.
            if (data == Escape)
            {
                RaiseKey(Key.Escape, '\u001b', RawInputModifiers.None);
                return;
            }

            _inputProcessor.ProcessChunk(data.EnumerateRunes().ToArray());
        }

        private IEnumerable<IMatcher<Rune>> CreateMatchers()
        {
            yield return new PasteBlockMatcher<Rune>(text => RaiseTextInput(text, Timestamp()), Identity);

            yield return new CsiKeyboardMatcher<Rune>(csiEvent =>
            {
                (Key key, char character, RawInputModifiers modifiers, bool _) =
                    VtInputDecoding.DecodeCsiKey(csiEvent);
                RaiseKey(key, character, modifiers);
            }, Identity);

            yield return new SgrMouseMatcher<Rune>(mouseEvent =>
            {
                (RawPointerEventType type, Point point, Vector? wheelDelta, RawInputModifiers modifiers) =
                    VtInputDecoding.DecodeSgrMouse(mouseEvent.button, mouseEvent.isRelease,
                        new Point(mouseEvent.x - 1, mouseEvent.y - 1), ref _moveModifiers);
                RaiseMouseEvent(type, point, wheelDelta, modifiers);
            }, Identity);

            yield return new SequenceTableMatcher<Rune, bool>(RaiseFocusEvent, Identity,
                [(Escape + "[I", true), (Escape + "[O", false)], _ => true);

            yield return new SequenceTableMatcher<Rune, Key>(key => RaiseKey(key, char.MinValue,
                RawInputModifiers.None), Identity, Ss3Keys, _ => true);

            // Alt+key arrives as ESC and the key's character
            yield return new RegexMatcher<Rune>(tuple => RaiseRune(tuple.Item2[1], RawInputModifiers.Alt), Identity,
                @"^\x1B[^\x1B\[O]?$", 2);

            // A burst of text that did not come as a bracketed paste
            yield return new TextInputMatcher<Rune>(tuple =>
            {
                CanBeHandledEventArgs canBeHandled = new();
                RaiseTextInput(tuple.Item1, Timestamp(), canBeHandled);
                if (!canBeHandled.Handled)
                    foreach (Rune rune in tuple.Item2)
                        RaiseRune(rune, RawInputModifiers.None);
            }, Identity, 10);

            yield return new GenericMatcher<Rune>(rune => RaiseRune(rune, RawInputModifiers.None));
        }

        /// <summary>Raises the key a single character stands for, as xterm.js encodes keys.</summary>
        private void RaiseRune(Rune rune, RawInputModifiers modifiers)
        {
            if (!rune.IsBmp)
            {
                RaiseTextInput(rune.ToString(), Timestamp());
                return;
            }

            char c = (char)rune.Value;
            (Key key, char character, RawInputModifiers keyModifiers) = c switch
            {
                '\r' or '\n' => (Key.Enter, '\r', RawInputModifiers.None),
                '\t' => (Key.Tab, '\t', RawInputModifiers.None),
                '\u007f' => (Key.Back, '\b', RawInputModifiers.None),
                '\b' => (Key.Back, '\b', RawInputModifiers.Control),
                '\u001b' => (Key.Escape, c, RawInputModifiers.None),
                '\0' => (Key.Space, c, RawInputModifiers.Control),
                // Ctrl+A to Ctrl+Z; 0 is handled above
                <= '\u001a' => (Key.A + (c - 1), c, RawInputModifiers.Control),
                '\u001c' => (Key.Oem5, c, RawInputModifiers.Control),
                '\u001d' => (Key.Oem6, c, RawInputModifiers.Control),
                '\u001e' => (Key.D6, c, RawInputModifiers.Control | RawInputModifiers.Shift),
                '\u001f' => (Key.OemMinus, c, RawInputModifiers.Control | RawInputModifiers.Shift),
                _ => (KeyOf(c), c, char.IsUpper(c) ? RawInputModifiers.Shift : RawInputModifiers.None)
            };

            RaiseKey(key, character, keyModifiers | modifiers);
        }

        private static Key KeyOf(char c)
        {
            return c switch
            {
                >= 'a' and <= 'z' => Key.A + (c - 'a'),
                >= 'A' and <= 'Z' => Key.A + (c - 'A'),
                >= '0' and <= '9' => Key.D0 + (c - '0'),
                ' ' => Key.Space,
                '.' => Key.OemPeriod,
                ',' => Key.OemComma,
                ';' => Key.OemSemicolon,
                '/' => Key.Oem2,
                '\\' => Key.Oem5,
                '=' => Key.OemPlus,
                '-' => Key.OemMinus,
                '[' => Key.Oem4,
                ']' => Key.Oem6,
                '\'' => Key.Oem7,
                '`' => Key.Oem3,
                _ => Key.None
            };
        }

        // xterm.js reports no key releases, so each key is pressed and released at once.
        private void RaiseKey(Key key, char character, RawInputModifiers modifiers)
        {
            RaiseKeyPress(key, character, modifiers, true, Timestamp());
            RaiseKeyPress(key, character, modifiers, false, Timestamp());
        }

        private static ulong Timestamp()
        {
            return (ulong)Environment.TickCount64;
        }

        private static Rune Identity(Rune rune)
        {
            return rune;
        }
    }
}
