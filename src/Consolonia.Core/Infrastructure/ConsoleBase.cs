using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Text;

namespace Consolonia.Core.Infrastructure
{
    /// <summary>
    ///     Base IConsole implementation
    /// </summary>
    /// <remarks>
    ///     This implements disposable and eventing for IConsoleInput and
    ///     wraps around internal IConsoleOutput.
    ///     Thread-safe
    /// </remarks>
    public abstract class ConsoleBase : PauseBase, IConsole, IDisposable
    {
        /// <summary>Matches a text area size report, "CSI 4;height;width t", with sizes in pixels.</summary>
        private static readonly Regex TextAreaSizeReport =
            new(@"\e\[4;(\d{1,5});(\d{1,5})t", RegexOptions.CultureInvariant);

        private readonly IConsoleOutput _consoleOutput;

        /// <summary>The cell size the terminal reported, unrounded; empty when it reported none.</summary>
        private Size _reportedCellPixelSize;

        protected ConsoleBase(IConsoleOutput consoleOutput)
        {
            if (consoleOutput is ConsoleBase)
                throw new ArgumentException("ConsoleBase cannot be used as a console output", nameof(consoleOutput));

            try
            {
                Console.TreatControlCAsInput = true;
            }
            catch (PlatformNotSupportedException)
            {
                // The browser's own System.Console has no Ctrl+C signal to suppress.
            }

            _consoleOutput = consoleOutput;

            if (consoleOutput is AnsiConsoleOutput ansiConsoleOutput)
            {
                ansiConsoleOutput.GetConsoleCellSizeHandler = GetConsoleCellSize;
                ansiConsoleOutput.RequestAnsiResponseHandler = RequestAnsiResponse;
            }

            Size = consoleOutput.Size;
        }

        protected bool Disposed { get; private set; }

        public override void PauseIO(Task task)
        {
            base.PauseIO(task);
            _consoleOutput.PauseIO(task);
        }

        protected void StartSizeCheckTimerAsync(uint slowInterval = 1500)
        {
            Task.Run(async () =>
            {
                while (!Disposed)
                {
                    await WaitPauseTaskIfNecessaryAsync();


                    int timeout = -1;
                    await DispatchInputAsync(() => { timeout = (int)(CheckSize() ? 1 : slowInterval); });
                    await Task.Delay(timeout);
                }
            }); //todo: we should rethrow in main thread, or may be we should keep the loop running, but raise some general handler if it already exists, like Dispatcher.UnhandledException or whatever + check other places we use Task.Run and async void
        }


#pragma warning disable CA1822 // todo: low is it legit to invoke static Dispatcher, do we have instance somehwere available?
        // ReSharper disable once MemberCanBeMadeStatic.Global
        protected async Task DispatchInputAsync(Action action)
#pragma warning restore CA1822
        {
            //todo: key and mouse input now can be dispatched on any thread (from avalonia 12)
            await Dispatcher.UIThread.InvokeAsync(action, DispatcherPriority.Input);
        }

        protected void DispatchInputAsyncWait(Action action)
        {
            DispatchInputAsync(action).GetAwaiter().GetResult();
        }

        #region IConsoleInput

        public event Action<Key, char, RawInputModifiers, bool, ulong, bool> KeyEvent;
        public event Action<RawPointerEventType, Point, Vector?, RawInputModifiers> MouseEvent;
        public event Action<bool> FocusEvent;
        public event Action<string, ulong, CanBeHandledEventArgs> TextInputEvent;
        public abstract void StartInputLoop();

        protected void RaiseMouseEvent(RawPointerEventType eventType, Point point, Vector? wheelDelta,
            RawInputModifiers modifiers)
        {
            // System.Diagnostics.Debug.WriteLine($"Mouse event: {eventType} [{point}] {wheelDelta} {modifiers}");
            MouseEvent?.Invoke(eventType, point, wheelDelta, modifiers);
        }

        protected void RaiseKeyPress(Key key, char character, RawInputModifiers modifiers, bool down, ulong timeStamp,
            bool tryAsTextInput = true)
        {
            KeyEvent?.Invoke(key, character, modifiers, down, timeStamp, tryAsTextInput);
        }

        protected void RaiseTextInput(string text, ulong timestamp, CanBeHandledEventArgs canBeHandledEventArgs = null)
        {
            TextInputEvent?.Invoke(text, timestamp, canBeHandledEventArgs ?? CanBeHandledEventArgs.Default);
        }

        protected void RaiseFocusEvent(bool focused)
        {
            FocusEvent?.Invoke(focused);
        }

        #endregion

        #region IConsoleOutput

        public PixelBufferSize Size
        {
            [MethodImpl(MethodImplOptions.Synchronized)]
            get => _consoleOutput.Size;
            set
            {
                lock (this)
                {
                    // ReSharper disable once UsageOfDefaultStructEquality //todo: low use special equality interfaces
                    if (_consoleOutput.Size.Equals(value))
                        return;

                    _consoleOutput.Size = value;
                }

                Resized?.Invoke();
            }
        }


        public ConsoleCapabilities Capabilities { get; protected set; }

        public int CellPixelWidth => _consoleOutput.CellPixelWidth;

        public int CellPixelHeight => _consoleOutput.CellPixelHeight;

        /// <summary>
        ///     True when the terminal can report the mouse in pixels (SGR-Pixels, DEC private mode 1016)
        ///     and has told us its cell size, without which those pixels cannot be turned back into cells.
        /// </summary>
        protected bool TerminalSupportsPixelMouse =>
            _consoleOutput.Capabilities.HasFlag(ConsoleCapabilities.SupportsPixelMouse) &&
            _reportedCellPixelSize is { Width: > 0, Height: > 0 };

        /// <summary>
        ///     Turns the position in an SGR-Pixels mouse report (one-based pixels) into a cell position,
        ///     keeping the fraction that says where in the cell the pointer is.
        /// </summary>
        protected Point PixelToCell(int x, int y)
        {
            return new Point(Math.Max(0, x - 1) / _reportedCellPixelSize.Width,
                Math.Max(0, y - 1) / _reportedCellPixelSize.Height);
        }

        public event Action Resized;

        public virtual void ClearScreen()
        {
            _consoleOutput.ClearScreen();
        }

        public virtual PixelBufferCoordinate GetCaretPosition()
        {
            return _consoleOutput.GetCaretPosition();
        }

        public virtual void HideCaret()
        {
            _consoleOutput.HideCaret();
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public virtual void PrepareConsole()
        {
            _consoleOutput.PrepareConsole();
            // the output says the terminal can report the mouse in pixels; the console says so only once it
            // has turned that on (see TerminalSupportsPixelMouse)
            Capabilities |= _consoleOutput.Capabilities & ~ConsoleCapabilities.SupportsPixelMouse;
        }

        public virtual void WritePixel(PixelBufferCoordinate position, in Pixel pixel)
        {
            _consoleOutput.WritePixel(position, in pixel);
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public virtual void RestoreConsole()
        {
            _consoleOutput.RestoreConsole();
            _consoleOutput.Flush();
        }

        public virtual void SetCaretPosition(PixelBufferCoordinate bufferPoint)
        {
            _consoleOutput.SetCaretPosition(bufferPoint);
        }

        public virtual void SetCaretStyle(CaretStyle caretStyle)
        {
            _consoleOutput.SetCaretStyle(caretStyle);
        }

        public virtual void SetTitle(string title)
        {
            _consoleOutput.SetTitle(title);
        }

        /// <inheritdoc />
        public IReadOnlySet<string> SupportedPointerShapes { get; protected set; } = new HashSet<string>();

        /// <summary>
        ///     True when the terminal takes X11 cursor names (xterm) rather than CSS ones; the shapes
        ///     in <see cref="SupportedPointerShapes" /> are CSS names either way.
        /// </summary>
        protected bool PointerShapesUseX11Names { get; set; }

        /// <inheritdoc />
        public virtual void SetPointerShape(string shape)
        {
            string name = PointerShapesUseX11Names ? PointerShapes.ToX11(shape) : shape;
            if (name == null)
                return;

            WriteText(Esc.SetPointerShape(name));
            Flush();
        }

        /// <summary>
        ///     Works out which mouse pointer shapes the terminal can draw itself (OSC 22), so the
        ///     pointer can be the terminal's own rather than a character.
        /// </summary>
        /// <param name="readAnswersUntilDeviceAttributes">
        ///     Reads whatever the terminal sends back, up to and including its Device Attributes
        ///     answer, or all it sent before going quiet. How input is read is the one part of the
        ///     probe that differs between consoles.
        /// </param>
        /// <remarks>
        ///     <para>
        ///         Kitty's support query names every shape an Avalonia cursor maps to, and is followed
        ///         by XTVERSION and then a Device Attributes request as a sentinel, which every
        ///         terminal answers. Everything up to the sentinel's answer is read, and what it means
        ///         is decided by <see cref="PointerShapes.Detect" />. A terminal that neither answers
        ///         nor is recognised keeps the character pointer.
        ///     </para>
        ///     <para>
        ///         The support query goes out in several parts rather than one because libtsm, and so
        ///         kmscon, keeps only the first 127 bytes of an OSC string and silently drops the rest:
        ///         a single query naming every shape was 186 bytes, and the names past the cut went
        ///         unanswered and were taken as unsupported.
        ///     </para>
        /// </remarks>
        protected void TryToSupportPointerShapes(Func<string> readAnswersUntilDeviceAttributes)
        {
            ArgumentNullException.ThrowIfNull(readAnswersUntilDeviceAttributes);

            foreach (IReadOnlyList<string> batch in PointerShapes.QueryBatches)
                WriteText(Esc.QueryPointerShapes(batch));
            WriteText(Esc.QueryTerminalVersion);
            WriteText("\u001b[c"); // sentinel: Device Attributes query
            Flush(); // the queries must actually reach the terminal, otherwise it never responds

            (IReadOnlySet<string> supported, bool usesX11Names) =
                PointerShapes.Detect(readAnswersUntilDeviceAttributes(), Environment.GetEnvironmentVariable);
            SupportedPointerShapes = supported;
            PointerShapesUseX11Names = usesX11Names;
        }

        public virtual void ShowCaret()
        {
            _consoleOutput.ShowCaret();
        }

        public virtual void BeginUpdate()
        {
            _consoleOutput.BeginUpdate();
        }

        public virtual void EndUpdate(PixelBuffer screen)
        {
            _consoleOutput.EndUpdate(screen);
        }

        public virtual void ResetCache()
        {
            _consoleOutput.ResetCache();
        }

        /// <summary>
        ///     Tells the output to create its image encoder, now that the application is set up.
        ///     See <see cref="AnsiConsoleOutput.RefreshImageEncoder" />.
        /// </summary>
        internal void RefreshImageEncoder()
        {
            if (_consoleOutput is not AnsiConsoleOutput ansiConsoleOutput)
                return;

            ansiConsoleOutput.RefreshImageEncoder();
            // This console copied the output's capabilities when the console was prepared. At that time the
            // output had no encoder yet. So add SupportsPixelImages if the output now has one.
            Capabilities |= _consoleOutput.Capabilities & ConsoleCapabilities.SupportsPixelImages;
        }

        public virtual void WriteText(string str)
        {
            _consoleOutput.WriteText(str);
        }

        public virtual void WriteBytes(ReadOnlySpan<byte> ascii)
        {
            _consoleOutput.WriteBytes(ascii);
        }

        protected bool CheckSize()
        {
            if (Size.Width == Console.WindowWidth && Size.Height == Console.WindowHeight) return false;
            Size = new PixelBufferSize((ushort)Console.WindowWidth, (ushort)Console.WindowHeight);
            return true;
        }

        protected virtual (int CellWidth, int CellHeight) GetConsoleCellSize()
        {
            int cols = Console.WindowWidth;
            int rows = Console.WindowHeight;

            string response = RequestAnsiResponse("\x1b[14t", 't', 200);

            // SGR-Pixels mouse positions are converted to cells with the unrounded cell size.
            if (TryParseTextAreaSize(response, cols, rows, out int widthPx, out int heightPx))
                _reportedCellPixelSize = new Size((double)widthPx / cols, (double)heightPx / rows);

            return CellSizeFromReport(response, cols, rows);
        }

        /// <summary>
        ///     Returns the cell size in pixels from a text area size report ("CSI 4;height;width t").
        ///     Returns 8x16 if the report is missing or malformed, or if it gives fewer pixels than cells.
        /// </summary>
        internal static (int CellWidth, int CellHeight) CellSizeFromReport(string response, int cols, int rows)
        {
            if (TryParseTextAreaSize(response, cols, rows, out int widthPx, out int heightPx))
                return (widthPx / cols, heightPx / rows);

            return (DefaultCellPixelSize.Width, DefaultCellPixelSize.Height);
        }

        /// <summary>
        ///     Finds the text area size in pixels in a reply to "CSI 14 t". Returns false if there is no
        ///     report, or if it gives a cell less than one pixel (that would scale images to nothing).
        /// </summary>
        private static bool TryParseTextAreaSize(string response, int cols, int rows, out int widthPx,
            out int heightPx)
        {
            // A stray keypress can arrive before or after the reply, so search for the reply in the text.
            Match report = TextAreaSizeReport.Match(response);
            heightPx = report.Success ? int.Parse(report.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            widthPx = report.Success ? int.Parse(report.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            return cols > 0 && rows > 0 && widthPx >= cols && heightPx >= rows;
        }

        protected virtual string RequestAnsiResponse(string request, char terminator, int timeoutMs)
        {
            // When stdin is redirected, there is no terminal to reply and Console.KeyAvailable throws.
            // Return no reply, so every query uses its fallback.
            if (Console.IsInputRedirected)
                return string.Empty;

            // conhost/ConPTY turns terminal replies into key events and drops APC replies (such as the
            // kitty graphics reply). Virtual terminal input passes the reply through unchanged.
            using VirtualTerminalInput.Scope scope = VirtualTerminalInput.Enable();

            WriteText(request);
            Flush();

            return ReadUntil(response => response.EndsWith(terminator), timeoutMs, () => Console.KeyAvailable,
                () => Console.ReadKey(true).KeyChar.ToString());
        }

        /// <summary>
        ///     Reads until the response is complete, the time is up, or <paramref name="read" /> returns null at the
        ///     end of the input. Returns what was read.
        /// </summary>
        internal static string ReadUntil(Func<string, bool> isComplete, int timeoutMs, Func<bool> isInputAvailable,
            Func<string> read)
        {
            var response = new StringBuilder();
            long deadline = Environment.TickCount64 + timeoutMs;
            while (Environment.TickCount64 < deadline)
            {
                if (!isInputAvailable())
                {
                    // Without this sleep, polling would keep a CPU core busy for the whole timeout on
                    // terminals that never reply.
                    Thread.Sleep(1);
                    continue;
                }

                string text = read();
                if (text == null)
                    break;

                response.Append(text);
                if (isComplete(response.ToString()))
                    break;
            }

            return response.ToString();
        }

        #endregion

        #region IDisposable

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                RestoreConsole();

                Disposed = true;
            }
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public void Dispose()
        {
#pragma warning disable CA1063 // Implement IDisposable Correctly
#pragma warning disable CA1303 // Do not pass literals as localized parameters
            Dispose(true);
            GC.SuppressFinalize(this);
#pragma warning restore CA1063 // Implement IDisposable Correctly
#pragma warning restore CA1303 // Do not pass literals as localized parameters
        }

        public void Flush()
        {
            _consoleOutput.Flush();
        }

        #endregion
    }
}