using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Input;
using Consolonia.Controls;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.Text;
using Consolonia.PlatformSupport.Clipboard;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
#pragma warning disable CA1416 // Validate platform compatibility
    [TestFixture]
    public class ClipboardTests
    {
        [Test]
        public async Task ConsoleClipboardTest()
        {
            var clipboard = new ConsoleClipboard();

            string text = await SetClipboardContentGetAndAssert(clipboard);
            Assert.IsNull(text);
        }

        [Test]
        public async Task Osc52ClipboardCopiesToTheTerminal()
        {
            var output = new RecordingConsoleOutput();
            var clipboard = new Osc52Clipboard(output);

            await clipboard.SetDataAsync(new AsyncDataTransfer(new AsyncDataTransferItem("Grüße ✓", DataFormat.Text)));

            Assert.That(output.Written, Is.EqualTo(new[] { "\u001b]52;c;R3LDvMOfZSDinJM=\u001b\\", "flush" }));
            IAsyncDataTransfer data = await clipboard.TryGetDataAsync();
            Assert.That(await data.TryGetTextAsync(), Is.EqualTo("Grüße ✓"));
        }

        [Test]
        public async Task Osc52ClipboardWritesNothingForNullText()
        {
            var output = new RecordingConsoleOutput();
            var clipboard = new Osc52Clipboard(output);

            await clipboard.SetTextAsync(null);

            Assert.That(output.Written, Is.Empty);
        }

        [Test]
        public async Task Osc52ClipboardClearsTheTerminalClipboard()
        {
            var output = new RecordingConsoleOutput();
            var clipboard = new Osc52Clipboard(output);
            await clipboard.SetTextAsync("secret");
            output.Written.Clear();

            await clipboard.ClearAsync();

            Assert.That(output.Written, Is.EqualTo(new[] { "\u001b]52;c;\u001b\\", "flush" }));
            Assert.That(await clipboard.GetTextAsync(), Is.Null);
        }

        [TestCase("SSH_TTY", "/dev/pts/0", true)]
        [TestCase("SSH_CONNECTION", "10.0.0.2 52000 10.0.0.1 22", true)]
        [TestCase("TERM", "xterm-256color", false)]
        public void SshSessionIsDetectedFromItsEnvironment(string name, string value, bool expected)
        {
            Assert.That(PlatformSupportExtensions.IsSshSession(n => n == name ? value : null), Is.EqualTo(expected));
        }

        [TestCase("xterm-256color", typeof(Osc52Clipboard))]
        [TestCase(null, typeof(Osc52Clipboard))]
        [TestCase("linux", typeof(ConsoleClipboard))]
        public void TerminalClipboardSkipsOsc52OnTheLinuxConsole(string term, Type expected)
        {
            ConsoleClipboard clipboard =
                PlatformSupportExtensions.CreateTerminalClipboard(n => n == "TERM" ? term : null);

            Assert.That(clipboard.GetType(), Is.EqualTo(expected));
        }

        [NonParallelizable] // PATH is process-wide
        [Platform("Linux")]
        [TestCase("xterm-256color", typeof(Osc52Clipboard))]
        [TestCase("linux", typeof(ConsoleClipboard))]
        public void LinuxClipboardSkipsXClipWithoutADisplay(string term, Type expected)
        {
            string path = Environment.GetEnvironmentVariable("PATH");
            string directory = Directory.CreateTempSubdirectory().FullName;
            string xclip = Path.Combine(directory, "xclip");

            try
            {
                File.WriteAllText(xclip, "#!/bin/sh\nexit 1\n");
                File.SetUnixFileMode(xclip, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                Environment.SetEnvironmentVariable("PATH", $"{directory}:{path}");

                ConsoleClipboard clipboard =
                    PlatformSupportExtensions.CreateLinuxClipboard(n => n == "TERM" ? term : null);

                Assert.That(clipboard.GetType(), Is.EqualTo(expected));
            }
            finally
            {
                Environment.SetEnvironmentVariable("PATH", path);
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void SetClipboardEncodesTheTextAsUtf8Base64()
        {
            Assert.That(Esc.SetClipboard("Hello"), Is.EqualTo("\u001b]52;c;SGVsbG8=\u001b\\"));
            Assert.That(Esc.SetClipboard(string.Empty), Is.EqualTo("\u001b]52;c;\u001b\\"));
        }

        private static async Task<string> SetClipboardContentGetAndAssert(ConsoleClipboard clipboard)
        {
            await clipboard.SetDataAsync(
                new AsyncDataTransfer(new AsyncDataTransferItem("Hello, World!", DataFormat.Text)));
            IAsyncDataTransfer data = await clipboard.TryGetDataAsync();
            string text = await data.TryGetTextAsync();
            Assert.AreEqual("Hello, World!", text);

            await clipboard.ClearAsync();
            data = await clipboard.TryGetDataAsync();
            text = await data.TryGetTextAsync();
            return text;
        }


        [Test]
        [Ignore("This doesn't run on server because X11 no there")]
        public async Task PlatformClipboardTest()
        {
            ConsoleClipboard clipboard = Environment.OSVersion.Platform switch
            {
                PlatformID.Win32NT => new Win32Clipboard(),
                PlatformID.Unix => PlatformSupportExtensions.IsWslPlatform() ? new WslClipboard() : new X11Clipboard(),
                PlatformID.MacOSX => new MacClipboard(),
                _ => new ConsoleClipboard()
            };

            string origText = await clipboard.GetTextAsync();

            string text = await SetClipboardContentGetAndAssert(clipboard);
            Assert.IsTrue(string.IsNullOrEmpty(text));

            // restore clipboard
            await clipboard.SetTextAsync(origText);
        }

        // NOTE: This can mess up your clipboard state !

        private sealed class RecordingConsoleOutput : IConsoleOutput
        {
            public List<string> Written { get; } = [];

            public ConsoleCapabilities Capabilities => ConsoleCapabilities.None;
            public PixelBufferSize Size { get; set; } = new(80, 25);

            public void WriteText(string str)
            {
                Written.Add(str);
            }

            public void Flush()
            {
                Written.Add("flush");
            }

            public void SetTitle(string title)
            {
            }

            public void SetCaretPosition(PixelBufferCoordinate bufferPoint)
            {
            }

            public PixelBufferCoordinate GetCaretPosition()
            {
                return default;
            }

            public void SetCaretStyle(CaretStyle caretStyle)
            {
            }

            public void HideCaret()
            {
            }

            public void ShowCaret()
            {
            }

            public void PrepareConsole()
            {
            }

            public void RestoreConsole()
            {
            }

            public void ClearScreen()
            {
            }

            public void WritePixel(PixelBufferCoordinate position, in Pixel pixel)
            {
            }

            public void PauseIO(Task task)
            {
            }
        }
    }
}