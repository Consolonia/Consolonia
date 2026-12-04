using System.Runtime.Versioning;
using Consolonia.PlatformSupport;
using NUnit.Framework;
using static Vanara.PInvoke.Kernel32;

namespace Consolonia.Core.Tests
{
    [TestFixture]
    [SupportedOSPlatform("windows")]
    public class Win32ConsolePasteDetectionTests
    {
        private const ushort VkShift = 0x10;
        private const ushort VkDown = 0x28;

        private static INPUT_RECORD Key(bool down, char character = '\0', ushort virtualKey = 0)
        {
            return new INPUT_RECORD
            {
                EventType = EVENT_TYPE.KEY_EVENT,
                Event =
                {
                    KeyEvent = new KEY_EVENT_RECORD
                    {
                        bKeyDown = down, wRepeatCount = 1, uChar = character, wVirtualKeyCode = virtualKey
                    }
                }
            };
        }

        [Test]
        public void KeyWithoutCharacterPressedAndReleasedInOneReadIsNotAPaste()
        {
            INPUT_RECORD[] records = [Key(true, virtualKey: VkDown), Key(false, virtualKey: VkDown)];

            Assert.That(Win32Console.MayBeClipboardPaste(records), Is.False);
        }

        [Test]
        public void CharacterReleasedNextToKeyWithoutCharacterIsNotAPaste()
        {
            INPUT_RECORD[] records = [Key(false, 'a'), Key(true, virtualKey: VkDown)];

            Assert.That(Win32Console.MayBeClipboardPaste(records), Is.False);
        }

        [Test]
        public void TypedCharactersInOneReadMayBeAPaste()
        {
            INPUT_RECORD[] records =
            [
                Key(true, virtualKey: VkShift), Key(true, 'H'), Key(false, 'H'), Key(false, virtualKey: VkShift),
                Key(true, 'i'), Key(false, 'i')
            ];

            Assert.That(Win32Console.MayBeClipboardPaste(records), Is.True);
        }

        [Test]
        public void SingleKeyRecordIsNotAPaste()
        {
            Assert.That(Win32Console.MayBeClipboardPaste([Key(true, 'a')]), Is.False);
        }
    }
}
