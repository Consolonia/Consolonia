using System;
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
    }
}
