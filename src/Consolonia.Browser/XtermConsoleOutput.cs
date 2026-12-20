using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.Versioning;
using System.Text;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.Text;

namespace Consolonia.Browser
{
    /// <summary>
    ///     The ANSI output of <see cref="AnsiConsoleOutput" />, collected per frame and handed to xterm.js in
    ///     one write when flushed.
    /// </summary>
    [SupportedOSPlatform("browser")]
    [SuppressMessage("Design", "CA1001", Justification = "The frame writer holds only a StringBuilder")]
    internal sealed class XtermConsoleOutput : AnsiConsoleOutput
    {
        private readonly FrameWriter _writer = new();

        protected override TextWriter Out => _writer;

        /// <summary>
        ///     Stands in for <see cref="AnsiConsoleOutput.PrepareConsole" />, which probes the process console.
        ///     xterm.js is known, so nothing needs probing.
        /// </summary>
        public void Initialize(PixelBufferSize size, ConsoleCapabilities capabilities, int cellPixelWidth,
            int cellPixelHeight)
        {
            Size = size;
            Capabilities = capabilities;
            CellPixelWidth = cellPixelWidth;
            CellPixelHeight = cellPixelHeight;

            WriteText(Esc.EnableAlternateBuffer);
            ClearScreen();
        }

        private sealed class FrameWriter : TextWriter
        {
            private readonly StringBuilder _frame = new(1 << 16);

            public override Encoding Encoding => Encoding.Unicode;

            public override void Write(char value)
            {
                _frame.Append(value);
            }

            public override void Write(string value)
            {
                _frame.Append(value);
            }

            public override void Write(ReadOnlySpan<char> buffer)
            {
                _frame.Append(buffer);
            }

            public override void Flush()
            {
                if (_frame.Length == 0)
                    return;

                BrowserInterop.Write(_frame.ToString());
                _frame.Clear();
            }
        }
    }
}
