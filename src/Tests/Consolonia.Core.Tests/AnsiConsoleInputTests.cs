using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    public class AnsiConsoleInputTests
    {
        [SetUp]
        public void SetUp()
        {
            _events = [];
            _input = new AnsiConsoleInput();
            _input.KeyInput += (key, character, modifiers, isDown) =>
            {
                string prefix = modifiers == RawInputModifiers.None ? "" : modifiers + "+";
                string suffix = character < ' ' ? "" : $"'{character}'";
                _events.Add($"{(isDown ? "" : "up ")}{prefix}{key}{suffix}");
            };
            _input.TextInput += text => _events.Add($"text {text}");
            _input.Paste += text => _events.Add($"paste {text}");
            _input.Mouse += (button, x, y, isRelease) =>
                _events.Add($"mouse {button} {x},{y}{(isRelease ? " up" : "")}");
            _input.Focus += focused => _events.Add($"focus {focused}");
        }

        private List<string> _events;
        private AnsiConsoleInput _input;

        private IEnumerable<string> Presses => _events.Where(e => !e.StartsWith("up ", StringComparison.Ordinal));

        // Characters
        [TestCase("a", "text a")]
        [TestCase("héllo 😀", "text héllo 😀")]
        [TestCase("\r", "Return")]
        [TestCase("\n", "Return")]
        [TestCase("\t", "Tab")]
        [TestCase("\u007f", "Back")]
        [TestCase("\b", "Back")]
        [TestCase("\0", "Control+Space' '")]
        [TestCase("\u0001", "Control+A'a'")]
        [TestCase("\u0003", "Control+C'c'")]
        [TestCase("\u001a", "Control+Z'z'")]
        [TestCase("\u001c", "Control+OemPipe'\\'")]
        // Alt
        [TestCase("\u001bx", "Alt+X'x'")]
        [TestCase("\u001bX", "Alt, Shift+X'X'")]
        [TestCase("\u001b1", "Alt+D1'1'")]
        [TestCase("\u001b\u0001", "Alt, Control+A'a'")]
        [TestCase("\u001b\u007f", "Alt+Back")]
        // Arrows and navigation, in cursor and application mode
        [TestCase("\u001b[A", "Up")]
        [TestCase("\u001bOA", "Up")]
        [TestCase("\u001b[1;5C", "Control+Right")]
        [TestCase("\u001b[1;8D", "Alt, Control, Shift+Left")]
        [TestCase("\u001b[H", "Home")]
        [TestCase("\u001b[7~", "Home")]
        [TestCase("\u001b[4~", "End")]
        [TestCase("\u001b[3;2~", "Shift+Delete")]
        [TestCase("\u001b[Z", "Shift+Tab")]
        [TestCase("\u001bOM", "Return")]
        [TestCase("\u001bOs", "D3'3'")]
        // Function keys
        [TestCase("\u001bOP", "F1")]
        [TestCase("\u001b[1;2R", "Shift+F3")]
        [TestCase("\u001b[R", "F3")]
        [TestCase("\u001b[[C", "F3")]
        [TestCase("\u001b[24;6~", "Control, Shift+F12")]
        // modifyOtherKeys and the Kitty keyboard protocol
        [TestCase("\u001b[27;5;13~", "Control+Return")]
        [TestCase("\u001b[97;5u", "Control+A'a'")]
        [TestCase("\u001b[49:33;2u", "Shift+D1'!'")]
        [TestCase("\u001b[57443u", "LeftAlt")]
        // Mouse and focus
        [TestCase("\u001b[<0;40;12M", "mouse 0 40,12")]
        [TestCase("\u001b[<0;40;12m", "mouse 0 40,12 up")]
        [TestCase("\u001b[<65;1;2M", "mouse 65 1,2")]
        [TestCase("\u001b[I", "focus True")]
        [TestCase("\u001b[O", "focus False")]
        public void Decodes(string input, string expected)
        {
            _input.Decode(input);

            Assert.That(Presses, Is.EqualTo(new[] { expected }));
            Assert.That(_input.IsPending, Is.False);
        }

        [TestCase("\u001b[?62;4;22c", TestName = "Device attributes")]
        [TestCase("\u001b[?1016;1$y", TestName = "Mode report")]
        [TestCase("\u001b[4;800;1600t", TestName = "Window size")]
        [TestCase("\u001b[12;40R", TestName = "Cursor position")]
        [TestCase("\u001b[1;40R", TestName = "Cursor position in row 1")]
        [TestCase("\u001b]22;pointer\u001b\\", TestName = "OSC ended by ST")]
        [TestCase("\u001b]22;pointer\u0007", TestName = "OSC ended by BEL")]
        [TestCase("\u001bP>|xterm(390)\u001b\\", TestName = "DCS")]
        [TestCase("\u001b_Gi=31;OK\u001b\\", TestName = "APC")]
        [TestCase("\u001b[99~", TestName = "Unknown key number")]
        public void RepliesToQueriesAreNotKeys(string input)
        {
            _input.Decode(input);

            Assert.That(_events, Is.Empty);
            Assert.That(_input.IsPending, Is.False);
        }

        [Test]
        public void AnySplitGivesTheSameEvents()
        {
            const string input =
                "\u001b[1;5C\u001b[<0;40;12Mab\u001bOA\u001b[200~x\r\u001b[Ay\u001b[201~\u001bz\u001b[97;5u";
            _input.Decode(input);
            string[] whole = [.. _events];
            Assert.That(whole, Does.Contain("paste x\n\u001b[Ay"));

            for (int split = 1; split < input.Length; split++)
            {
                SetUp();
                _input.Decode(input.AsSpan(0, split));
                _input.Decode(input.AsSpan(split));
                // Text in two reads comes as two events.
                string joined = string.Join("|", _events).Replace("text a|text b", "text ab");
                Assert.That(joined, Is.EqualTo(string.Join("|", whole)), $"split at {split}");
            }
        }

        [Test]
        public void ALongStringIsDroppedToItsEnd([Values("\u0007", "\u001b\\")] string end)
        {
            _input.Decode("\u001b]52;c;" + new string('A', 1000) + end + "x");

            Assert.That(_events, Is.EqualTo(new[] { "text x" }));
        }

        [Test]
        public void AnotherSequenceEndsAString()
        {
            // Alt+Shift+P held down, then released
            _input.Decode("\u001bP\u001bP\u001bP");
            _input.Flush();
            _input.Decode("x");

            Assert.That(Presses, Is.EqualTo(new[] { "Alt, Shift+P'P'", "text x" }));
        }

        [Test]
        public void DroppingAnUnfinishedStringLetsTypingGoOn([Values(']', 'P', '_')] char start)
        {
            _input.Decode($"\u001b{start}abc");
            Assert.That(_input.IsInString, Is.True);

            _input.DropString();
            _input.Decode("x");

            Assert.That(_events, Is.EqualTo(new[] { "text x" }));
        }

        [Test]
        public void DropStringKeepsOtherSequences()
        {
            _input.Decode("\u001b[<0;4");
            Assert.That(_input.IsInString, Is.False);
            _input.DropString();
            _input.Decode("0;12M");

            Assert.That(_events, Is.EqualTo(new[] { "mouse 0 40,12" }));
        }

        [Test]
        public void ASurrogatePairInTwoReadsIsOneText()
        {
            foreach (char c in "a😀b")
                _input.Decode([c]);

            Assert.That(_events, Is.EqualTo(new[] { "text a", "text 😀", "text b" }));
        }

        [Test]
        public void HalfASurrogatePairDoesNotHoldUpTheNextKey()
        {
            _input.Decode("\ud83d");
            _input.Decode("\r");

            Assert.That(Presses, Is.EqualTo(new[] { "text \ud83d", "Return" }));
        }

        [Test]
        public void KeysThatArriveTogetherAreOneText()
        {
            _input.DecodeKeys("héllo 😀".Select(Typed));

            Assert.That(_events, Is.EqualTo(new[] { "text héllo 😀" }));
        }

        [Test]
        public void ASurrogatePairReadAsTwoKeysIsOneText()
        {
            foreach (char c in "😀")
                _input.DecodeKeys([Typed(c)]);

            Assert.That(_events, Is.EqualTo(new[] { "text 😀" }));
        }

        [Test]
        public void KeysThatSpellASequenceAreDecoded()
        {
            foreach (char c in "\u001b[<0;40;12M")
                _input.DecodeKeys([Typed(c)]);

            Assert.That(_events, Is.EqualTo(new[] { "mouse 0 40,12" }));
        }

        [Test]
        public void KeysWithoutACharacterStayInOrder()
        {
            _input.DecodeKeys([
                Typed('a'),
                new ConsoleKeyInfo('\0', ConsoleKey.LeftArrow, true, false, false),
                new ConsoleKeyInfo('x', ConsoleKey.X, false, true, false),
                new ConsoleKeyInfo('\t', ConsoleKey.Tab, true, false, false),
                Typed('b')
            ]);

            Assert.That(Presses,
                Is.EqualTo(new[] { "text a", "Shift+Left", "Alt+X'x'", "Shift+Tab", "text b" }));
        }

        [Test]
        public void AKeyWithoutACharacterEndsTheWaitAfterEscape()
        {
            _input.DecodeKeys([
                Typed('\u001b'), new ConsoleKeyInfo('\0', ConsoleKey.UpArrow, false, false, false)
            ]);

            Assert.That(Presses, Is.EqualTo(new[] { "Escape", "Up" }));
        }

        private static ConsoleKeyInfo Typed(char c)
        {
            return new ConsoleKeyInfo(c, default, false, false, false);
        }

        [Test]
        public void EscapeIsTheEscKeyOnlyOnceNothingFollows()
        {
            _input.Decode("\u001b");
            Assert.That(_events, Is.Empty);
            Assert.That(_input.IsAmbiguous, Is.True);

            _input.Flush();
            Assert.That(_events, Is.EqualTo(new[] { "Escape", "up Escape" }));
            Assert.That(_input.IsPending, Is.False);
        }

        [Test]
        public void TwoEscapesAreTwoEscKeys()
        {
            _input.Decode("\u001b\u001b");
            _input.Flush();

            Assert.That(Presses, Is.EqualTo(new[] { "Escape", "Escape" }));
        }

        [TestCase("\u001b[", "Alt+Oem4'['")]
        [TestCase("\u001bO", "Alt, Shift+O'O'")]
        [TestCase("\u001b]", "Alt+OemCloseBrackets']'")]
        public void AltWithACharacterThatCouldStartASequence(string input, string expected)
        {
            _input.Decode(input);
            Assert.That(_events, Is.Empty);

            _input.Flush();
            Assert.That(Presses, Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void FlushKeepsASequenceThatHasStarted()
        {
            _input.Decode("\u001b[<0;4");
            _input.Flush();
            _input.Decode("0;12M");

            Assert.That(_events, Is.EqualTo(new[] { "mouse 0 40,12" }));
        }

        [Test]
        public void FlushDoesNotEndAPaste()
        {
            _input.Decode("\u001b[200~one");
            _input.Flush();
            _input.Decode(" two\u001b[201~");

            Assert.That(_events, Is.EqualTo(new[] { "paste one two" }));
        }

        [Test]
        public void ReleasesComeFromTheTerminalWhenItReportsThem()
        {
            _input.Decode("\u001b[A");
            Assert.That(_events, Is.EqualTo(new[] { "Up", "up Up" }));

            _events.Clear();
            _input.ReportsKeyReleases = true;
            _input.Decode("\u001b[A");
            Assert.That(_events, Is.EqualTo(new[] { "Up" }));
            _input.Decode("\u001b[1;1:3A");
            Assert.That(_events, Is.EqualTo(new[] { "Up", "up Up" }));
        }
    }
}