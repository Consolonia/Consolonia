using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;

namespace Consolonia.Core.Helpers.InputProcessing
{
    /// <summary>
    ///     Turns what <see cref="CsiKeyboardMatcher{T}" /> and <see cref="SgrMouseMatcher{T}" /> match into
    ///     Avalonia key and pointer input. Shared by every console that reads raw VT input.
    /// </summary>
    internal static class VtInputDecoding
    {
        private static readonly FlagTranslator<KittyKeyCode, Key>
            KittyKeyFlagTranslator = new([
                ((KittyKeyCode)27, Key.Escape),
                ((KittyKeyCode)13, Key.Return),
                ((KittyKeyCode)9, Key.Tab),
                ((KittyKeyCode)127, Key.Back),
                ((KittyKeyCode)57348, Key.Insert),
                ((KittyKeyCode)57349, Key.Delete),
                ((KittyKeyCode)57350, Key.Left),
                ((KittyKeyCode)57351, Key.Right),
                ((KittyKeyCode)57352, Key.Up),
                ((KittyKeyCode)57353, Key.Down),
                ((KittyKeyCode)57354, Key.PageUp),
                ((KittyKeyCode)57355, Key.PageDown),
                ((KittyKeyCode)57356, Key.Home),
                ((KittyKeyCode)57357, Key.End),
                ((KittyKeyCode)57358, Key.CapsLock),
                ((KittyKeyCode)57359, Key.Scroll),
                ((KittyKeyCode)57360, Key.NumLock),
                ((KittyKeyCode)57361, Key.PrintScreen),
                ((KittyKeyCode)57362, Key.Pause),
                ((KittyKeyCode)57363, Key.Apps),
                ((KittyKeyCode)57364, Key.F1),
                ((KittyKeyCode)57365, Key.F2),
                ((KittyKeyCode)57366, Key.F3),
                ((KittyKeyCode)57367, Key.F4),
                ((KittyKeyCode)57368, Key.F5),
                ((KittyKeyCode)57369, Key.F6),
                ((KittyKeyCode)57370, Key.F7),
                ((KittyKeyCode)57371, Key.F8),
                ((KittyKeyCode)57372, Key.F9),
                ((KittyKeyCode)57373, Key.F10),
                ((KittyKeyCode)57374, Key.F11),
                ((KittyKeyCode)57375, Key.F12),
                ((KittyKeyCode)57376, Key.F13),
                ((KittyKeyCode)57377, Key.F14),
                ((KittyKeyCode)57378, Key.F15),
                ((KittyKeyCode)57379, Key.F16),
                ((KittyKeyCode)57380, Key.F17),
                ((KittyKeyCode)57381, Key.F18),
                ((KittyKeyCode)57382, Key.F19),
                ((KittyKeyCode)57383, Key.F20),
                ((KittyKeyCode)57384, Key.F21),
                ((KittyKeyCode)57385, Key.F22),
                ((KittyKeyCode)57386, Key.F23),
                ((KittyKeyCode)57387, Key.F24),
                ((KittyKeyCode)57441, Key.LeftShift),
                ((KittyKeyCode)57442, Key.LeftCtrl),
                ((KittyKeyCode)57443, Key.LeftAlt),
                ((KittyKeyCode)57444, Key.LWin),
                ((KittyKeyCode)57447, Key.RightShift),
                ((KittyKeyCode)57448, Key.RightCtrl),
                ((KittyKeyCode)57449, Key.RightAlt),
                ((KittyKeyCode)57450, Key.RWin)
            ]);

        /// <summary>
        ///     Legacy CSI letter terminators
        /// </summary>
        private static readonly FlagTranslator<CsiLetterKeyCode, Key>
            CsiLetterKeyFlagTranslator = new([
                ((CsiLetterKeyCode)'A', Key.Up),
                ((CsiLetterKeyCode)'B', Key.Down),
                ((CsiLetterKeyCode)'C', Key.Right),
                ((CsiLetterKeyCode)'D', Key.Left),
                ((CsiLetterKeyCode)'H', Key.Home),
                ((CsiLetterKeyCode)'F', Key.End),
                ((CsiLetterKeyCode)'P', Key.F1),
                ((CsiLetterKeyCode)'Q', Key.F2),
                ((CsiLetterKeyCode)'R', Key.F3),
                ((CsiLetterKeyCode)'S', Key.F4),
                ((CsiLetterKeyCode)'Z', Key.Tab),
                ((CsiLetterKeyCode)'E', Key.Clear)
            ]);

        /// <summary>
        ///     Legacy CSI tilde key numbers
        /// </summary>
        private static readonly FlagTranslator<CsiTildeKeyCode, Key>
            CsiTildeKeyFlagTranslator = new([
                ((CsiTildeKeyCode)1, Key.Home),
                ((CsiTildeKeyCode)2, Key.Insert),
                ((CsiTildeKeyCode)3, Key.Delete),
                ((CsiTildeKeyCode)4, Key.End),
                ((CsiTildeKeyCode)5, Key.PageUp),
                ((CsiTildeKeyCode)6, Key.PageDown),
                ((CsiTildeKeyCode)11, Key.F1),
                ((CsiTildeKeyCode)12, Key.F2),
                ((CsiTildeKeyCode)13, Key.F3),
                ((CsiTildeKeyCode)14, Key.F4),
                ((CsiTildeKeyCode)15, Key.F5),
                ((CsiTildeKeyCode)17, Key.F6),
                ((CsiTildeKeyCode)18, Key.F7),
                ((CsiTildeKeyCode)19, Key.F8),
                ((CsiTildeKeyCode)20, Key.F9),
                ((CsiTildeKeyCode)21, Key.F10),
                ((CsiTildeKeyCode)23, Key.F11),
                ((CsiTildeKeyCode)24, Key.F12)
            ]);

        /// <summary>
        ///     Decodes a CSI u, CSI letter or CSI tilde key. A key that has no mapping goes through
        ///     <see cref="NotSupportedRequestCode.InputNotSupported" />.
        /// </summary>
        public static (Key key, char character, RawInputModifiers modifiers, bool isDown) DecodeCsiKey((int keyCode,
            int modifiers,
            int eventType,
            char terminator,
            int shiftedKeyCode) csiEvent)
        {
            int keyCode = csiEvent.keyCode;
            int shiftedKeyCode = csiEvent.shiftedKeyCode;
            int modifierValue = csiEvent.modifiers - 1; // Protocol uses modifiers + 1
            int eventType = csiEvent.eventType;
            char terminator = csiEvent.terminator;

            // event type 3 = release, we handle press (1) and repeat (2)
            bool isDown = eventType != 3;

            var rawModifiers = RawInputModifiers.None;
            if ((modifierValue & 1) != 0) rawModifiers |= RawInputModifiers.Shift;
            if ((modifierValue & 2) != 0) rawModifiers |= RawInputModifiers.Alt;
            if ((modifierValue & 4) != 0) rawModifiers |= RawInputModifiers.Control;
            bool isCapsLock = (modifierValue & 64) != 0;

            Key key;
            char character = char.MinValue;

            if (terminator != 'u' && terminator != '~' &&
                CsiLetterKeyFlagTranslator.Translate((CsiLetterKeyCode)terminator, true) is var letterKey &&
                letterKey != Key.None)
            {
                // Legacy CSI letter sequence (arrows, Home, End, F1-F4)
                key = letterKey;
                if (terminator == 'Z') rawModifiers |= RawInputModifiers.Shift;
            }
            else
            {
                switch (terminator)
                {
                    case '~' when
                        CsiTildeKeyFlagTranslator.Translate((CsiTildeKeyCode)keyCode, true) is var tildeKey &&
                        tildeKey != Key.None:
                        // Legacy CSI tilde sequence (Insert, Delete, PgUp, PgDn, F5-F12)
                        key = tildeKey;
                        break;
                    case 'u' when
                        KittyKeyFlagTranslator.Translate((KittyKeyCode)keyCode, true) is var mappedKey &&
                        mappedKey != Key.None:
                    {
                        key = mappedKey;
                        character = keyCode switch
                        {
                            13 => '\r',
                            9 => '\t',
                            127 => '\b',
                            27 => '\x1B',
                            _ => character
                        };
                        break;
                    }
                    case 'u' when IsPrintableBmp(keyCode):
                    {
                        character = (char)keyCode;
                        switch (keyCode)
                        {
                            case >= 'a' and <= 'z':
                                key = Key.A + (keyCode - 'a');
                                break;
                            case >= 'A' and <= 'Z':
                                key = Key.A + (keyCode - 'A');
                                rawModifiers |= RawInputModifiers.Shift;
                                break;
                            case >= '0' and <= '9':
                                key = Key.D0 + (keyCode - '0');
                                break;
                            case ' ':
                                key = Key.Space;
                                break;
                            case >= 32 and < 127:
                                key = (char)keyCode switch
                                {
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
                                break;
                            default:
                                key = Key.None;
                                break;
                        }

                        bool isShift = rawModifiers.HasFlag(RawInputModifiers.Shift);
                        if (isShift && IsPrintableBmp(shiftedKeyCode))
                        {
                            // for example, '!' for Shift+1
                            character = (char)shiftedKeyCode;
                            if (isCapsLock)
                                character = char.ToLowerInvariant(character);
                        }
                        else if (isShift ^ isCapsLock)
                        {
                            character = char.ToUpperInvariant(character);
                        }

                        break;
                    }
                    default:
                        key = ConsoloniaPlatform.RaiseNotSupported<Key>(NotSupportedRequestCode.InputNotSupported,
                            csiEvent);
                        break;
                }
            }

            return (key, character, rawModifiers, isDown);

            static bool IsPrintableBmp(int codePoint)
            {
                return codePoint is >= 32 and (< 0xD800 or > 0xF8FF and <= 0xFFFF);
            }
        }

        /// <summary>
        ///     Decodes an SGR mouse report whose position is already converted to a cell.
        /// </summary>
        /// <param name="buttonCode">The report's button code, with its modifier, motion and wheel bits.</param>
        /// <param name="isRelease">True for a release report (final 'm').</param>
        /// <param name="point">The cell the report is for.</param>
        /// <param name="moveModifiers">
        ///     The buttons held since the last press, added to plain moves. Updated on press and release.
        /// </param>
        public static (RawPointerEventType type, Point point, Vector? wheelDelta, RawInputModifiers modifiers)
            DecodeSgrMouse(int buttonCode, bool isRelease, Point point, ref RawInputModifiers moveModifiers)
        {
            const double velocity = 1;

            var modifiers = RawInputModifiers.None;
            if ((buttonCode & 4) != 0) modifiers |= RawInputModifiers.Shift;
            if ((buttonCode & 8) != 0) modifiers |= RawInputModifiers.Alt;
            if ((buttonCode & 16) != 0) modifiers |= RawInputModifiers.Control;

            int buttonIndex = buttonCode & 3;
            bool isMotion = (buttonCode & 32) != 0;
            bool isWheel = (buttonCode & 64) != 0;

            if (isWheel)
            {
                double delta = buttonIndex == 0 ? velocity : -velocity;
                return (RawPointerEventType.Wheel, point, new Vector(0, delta), modifiers);
            }

            RawInputModifiers buttonModifier = buttonIndex switch
            {
                0 => RawInputModifiers.LeftMouseButton,
                1 => RawInputModifiers.MiddleMouseButton,
                2 => RawInputModifiers.RightMouseButton,
                _ => RawInputModifiers.None
            };

            if (isMotion)
                return (RawPointerEventType.Move, point, null, modifiers | buttonModifier | moveModifiers);

            if (isRelease)
            {
                RawPointerEventType upType = buttonIndex switch
                {
                    0 => RawPointerEventType.LeftButtonUp,
                    1 => RawPointerEventType.MiddleButtonUp,
                    2 => RawPointerEventType.RightButtonUp,
                    _ => RawPointerEventType.LeftButtonUp
                };

                moveModifiers = RawInputModifiers.None;
                return (upType, point, null, modifiers | buttonModifier);
            }

            RawPointerEventType downType = buttonIndex switch
            {
                0 => RawPointerEventType.LeftButtonDown,
                1 => RawPointerEventType.MiddleButtonDown,
                2 => RawPointerEventType.RightButtonDown,
                _ => RawPointerEventType.LeftButtonDown
            };

            moveModifiers = modifiers | buttonModifier;
            return (downType, point, null, modifiers | buttonModifier);
        }

        #region FlagTranslatorAllowers

        private enum KittyKeyCode;

        private enum CsiLetterKeyCode;

        private enum CsiTildeKeyCode;

        #endregion
    }
}
