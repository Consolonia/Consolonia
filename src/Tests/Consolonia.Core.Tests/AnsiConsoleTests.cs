using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Drawing.PixelBufferImplementation.EgaConsoleColor;
using Consolonia.Core.Dummy;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class AnsiConsoleTests
    {
        [TestCase("\u001b[?1;2c", true, TestName = "xterm.js answers")]
        [TestCase("\u001b[?62;4;22c", true, TestName = "An answer with more attributes")]
        [TestCase("abc\u001b[?1;2c", true, TestName = "Keys typed before the answer are passed over")]
        [TestCase("", false, TestName = "No answer")]
        [TestCase("abc", false, TestName = "Typing alone is not an answer")]
        [TestCase("\u001b[?1;2", false, TestName = "Half an answer")]
        [TestCase("\u001b[c", false, TestName = "The request echoed back is not an answer")]
        public void DeviceAttributesAnswer(string response, bool expected)
        {
            Assert.That(AnsiConsole.IsDeviceAttributesAnswer(response), Is.EqualTo(expected));
        }

        [Test]
        public void WithoutATerminalItIsNotSupported()
        {
            Assume.That(Console.IsInputRedirected || Console.IsOutputRedirected, Is.True,
                "the test host has a real console");

            Assert.That(AnsiConsole.IsSupported(50), Is.False);
        }

        [Test]
        public void AProbeWithoutAnAnswerTimesOut()
        {
            string response = ConsoleBase.ReadUntil(AnsiConsole.IsDeviceAttributesAnswer, 50, () => false,
                () => throw new InvalidOperationException("nothing to read"));

            Assert.That(response, Is.Empty);
        }

        [Test]
        public void AProbeWaitsForALateAnswerInPartsAfterTypedKeys()
        {
            var parts = new Queue<string>(["abc", "\u001b[?1", ";2c", "after"]);
            int polls = 0;

            string response = ConsoleBase.ReadUntil(AnsiConsole.IsDeviceAttributesAnswer, 10000,
                () => ++polls % 3 == 0, parts.Dequeue);

            Assert.That(response, Is.EqualTo("abc\u001b[?1;2c"));
            Assert.That(parts, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void AProbeStopsAtTheEndOfTheInput()
        {
            var parts = new Queue<string>(["abc", null]);

            Assert.That(ConsoleBase.ReadUntil(_ => false, 10000, () => true, parts.Dequeue), Is.EqualTo("abc"));
        }

        [Test]
        [Timeout(10000)]
        public void ADispatchThatFailsIsReportedAndNotRetried()
        {
            var reported = new List<Exception>();

            bool isDispatcherRunning = AnsiConsole.DispatchEvents([() => { }],
                _ => throw new InvalidOperationException(), reported.Add);

            Assert.That(isDispatcherRunning, Is.True);
            Assert.That(reported, Has.Count.EqualTo(1));
        }

        [Test]
        public void NothingIsDispatchedWithoutEvents()
        {
            bool isDispatcherRunning = AnsiConsole.DispatchEvents([],
                _ => Assert.Fail("dispatched"), _ => Assert.Fail("reported"));

            Assert.That(isDispatcherRunning, Is.True);
        }

        [Test]
        public void AnEventThatThrowsDoesNotStopTheNextOnes()
        {
            var ran = new List<int>();
            var reported = new List<Exception>();
            List<Action> events =
            [
                () => ran.Add(1),
                () => throw new InvalidOperationException(),
                // Not a shutdown: an application's own cancellation
                () => throw new OperationCanceledException(),
                () => ran.Add(2)
            ];

            bool isDispatcherRunning = AnsiConsole.DispatchEvents(events, action => action(), reported.Add);

            Assert.That(isDispatcherRunning, Is.True);
            Assert.That(ran, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(reported.Select(e => e.GetType()),
                Is.EqualTo(new[] { typeof(InvalidOperationException), typeof(OperationCanceledException) }));
        }

        [TestCase("ab", false, "A'a' B'b'", TestName = "Short text is typed as keys")]
        [TestCase("abcdefghij", true, "try abcdefghij", TestName = "Long text is pasted")]
        [TestCase("aaaaaaaaaa", false, "try aaaaaaaaaa A'a' A'a' A'a' A'a' A'a' A'a' A'a' A'a' A'a' A'a'",
            TestName = "Long text that nothing takes is typed as keys")]
        [TestCase("😀", false, "try 😀", TestName = "A surrogate pair is never typed as keys")]
        public void RaiseTyped(string text, bool isHandled, string expected)
        {
            RecordingAnsiConsole console = CreateConsole(new RecordingOutput());
            var events = new List<string>();
            console.KeyEvent += (key, character, _, isDown, _, _) =>
            {
                if (isDown)
                    events.Add($"{key}'{character}'");
            };
            console.TextInputEvent += (input, _, canBeHandled) =>
            {
                events.Add($"try {input}");
                canBeHandled.Handled = isHandled;
            };

            console.RaiseTyped(text);

            Assert.That(string.Join(" ", events), Is.EqualTo(expected));
        }

        [Test]
        public void RestoreTurnsOffEveryModeThatPrepareTurnedOn()
        {
            var output = new RecordingOutput();
            RecordingAnsiConsole console = CreateConsole(output);

            console.PrepareConsole();
            string[] turnedOn = GetModes(output, 'h');
            output.Written.Clear();
            console.RestoreConsole();

            // Bracketed paste, buttons, drag, all moves, SGR coordinates
            Assert.That(turnedOn, Is.SupersetOf(new[] { "2004", "1000", "1002", "1003", "1006" }));
            Assert.That(GetModes(output, 'l'), Is.EquivalentTo(turnedOn));
        }

        [Test]
        public void TheFallbackColorModeIsRgbForAnAnsiTerminal()
        {
            Assert.That(PlatformSupportExtensions.GetFallbackColorMode(CreateConsole(new RecordingOutput())),
                Is.TypeOf<RgbConsoleColorMode>());
            Assert.That(PlatformSupportExtensions.GetFallbackColorMode(null), Is.TypeOf<EgaConsoleColorMode>());
        }

        private static string[] GetModes(RecordingOutput output, char final)
        {
            return Regex.Matches(string.Concat(output.Written), @"\e\[\?(\d+)" + final)
                .Select(match => match.Groups[1].Value).ToArray();
        }

        private static RecordingAnsiConsole CreateConsole(IConsoleOutput output)
        {
            // Without its constructor, which needs a terminal (see ConsoleProbeTests).
            var console = (RecordingAnsiConsole)RuntimeHelpers.GetUninitializedObject(typeof(RecordingAnsiConsole));
            GetConsoleOutput(console) = output;
            return console;
        }

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_consoleOutput")]
        private static extern ref IConsoleOutput GetConsoleOutput(ConsoleBase console);

#pragma warning disable CA1812 // made by RuntimeHelpers.GetUninitializedObject
        private sealed class RecordingAnsiConsole : AnsiConsole
#pragma warning restore CA1812
        {
            internal override void OpenStdin()
            {
            }

            internal override string ReadUntilDeviceAttributes()
            {
                return string.Empty;
            }
        }

        private sealed class RecordingOutput : DummyConsoleOutput, IConsoleOutput
        {
            public List<string> Written { get; } = [];

            void IConsoleOutput.WriteText(string str)
            {
                Written.Add(str);
            }
        }
    }
}
