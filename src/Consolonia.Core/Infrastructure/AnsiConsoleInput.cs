using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Avalonia.Input;
using Consolonia.Core.Helpers.InputProcessing;

namespace Consolonia.Core.Infrastructure
{
    /// <summary>
    ///     Decodes what an ANSI terminal sends (keys, text, paste, mouse and focus). The input counterpart of
    ///     <see cref="AnsiConsoleOutput" />. It does no I/O: its owner passes it the characters as they arrive.
    /// </summary>
    public sealed class AnsiConsoleInput
    {
        private const char Escape = '\u001b';
        private const char Bell = '\u0007';
        private const char Delete = '\u007f';
        private const string PasteEnd = "\u001b[201~";

        /// <summary>
        ///     A CSI sequence longer than this is not one we know. It is dropped, and the rest of it is read as text.
        /// </summary>
        private const int MaxSequenceLength = 256;

        private readonly StringBuilder _paste = new();
        private readonly StringBuilder _pending = new();
        private readonly StringBuilder _text = new();
        private bool _pasting;

        /// <summary>
        ///     True when the terminal reports key releases (Kitty keyboard protocol). Otherwise every press is
        ///     followed by a release.
        /// </summary>
        public bool ReportsKeyReleases { get; set; }

        /// <summary>True in the middle of a sequence or a paste.</summary>
        public bool IsPending => _pending.Length > 0 || _pasting;

        /// <summary>
        ///     True when only waiting can tell what was typed: ESC is the Esc key, unless more follows it.
        ///     Call <see cref="Flush" /> if nothing does.
        /// </summary>
        public bool IsAmbiguous => !_pasting && _pending.Length is 1 or 2 && _pending[0] == Escape;

        /// <summary>
        ///     True inside an OSC, DCS or APC string, which swallows input until it ends. Alt+] and a quick second key
        ///     look like the start of one. Call <see cref="DropString" /> if it does not end soon.
        /// </summary>
        public bool IsInString => !_pasting && _pending.Length > 2 && IsStringStart(_pending[1]);

        /// <summary>A key, its character ('\0' if none), the modifiers, and whether it went down.</summary>
        public event Action<Key, char, RawInputModifiers, bool> KeyInput;

        /// <summary>Printable characters that arrived together.</summary>
        public event Action<string> TextInput;

        public event Action<string> Paste;

        /// <summary>An SGR mouse report: button code, one-based x and y (cells or pixels), and whether it is a release.</summary>
        public event Action<int, int, int, bool> Mouse;

        public event Action<bool> Focus;

        public void Decode(ReadOnlySpan<char> input)
        {
            foreach (char c in input)
                Append(c);

            FlushText(true);
        }

        /// <summary>Decodes keys that <see cref="Console.ReadKey(bool)" /> returned, which may be parts of sequences.</summary>
        internal void DecodeKeys(IEnumerable<ConsoleKeyInfo> keys)
        {
            foreach (ConsoleKeyInfo info in keys)
            {
                bool isCharacter = info.KeyChar != '\0' &&
                                   !info.Modifiers.HasFlag(ConsoleModifiers.Alt) &&
                                   (info.Modifiers == 0 ||
                                    info.Key is not (ConsoleKey.Tab or ConsoleKey.Enter or ConsoleKey.Backspace));
                if (isCharacter || IsPending && info.KeyChar != '\0')
                {
                    Append(info.KeyChar);
                    continue;
                }

                FlushText();
                Flush();
                Key key = DefaultNetConsole.ConvertToKey(info.Key);
                RawInputModifiers modifiers = DefaultNetConsole.ConvertToModifiers(info.Modifiers);
                KeyInput?.Invoke(key, info.KeyChar, modifiers, true);
                KeyInput?.Invoke(key, info.KeyChar, modifiers, false);
            }

            FlushText(true);
        }

        /// <summary>Ends the wait described by <see cref="IsAmbiguous" />.</summary>
        public void Flush()
        {
            if (!IsAmbiguous)
                return;

            char? altKey = _pending.Length == 2 ? _pending[1] : null;
            _pending.Clear();
            if (altKey == null)
                RaiseCharacter(Escape);
            else
                RaiseCharacter(altKey.Value, RawInputModifiers.Alt);
        }

        /// <summary>Ends the string described by <see cref="IsInString" />.</summary>
        public void DropString()
        {
            if (IsInString)
                _pending.Clear();
        }

        private static bool IsStringStart(char c)
        {
            return c is ']' or 'P' or '_';
        }

        /// <summary>Raises the key that types the character.</summary>
        private void RaiseCharacter(char c, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            switch (c)
            {
                case '\0':
                    RaiseKey(' ', modifiers | RawInputModifiers.Control);
                    break;
                case '\b' or Delete:
                    RaiseKey(Delete, modifiers);
                    break;
                case '\n':
                    RaiseKey('\r', modifiers);
                    break;
                case '\t' or '\r' or Escape:
                    RaiseKey(c, modifiers);
                    break;
                case < '\u001b':
                    RaiseKey('a' + c - 1, modifiers | RawInputModifiers.Control);
                    break;
                case < ' ':
                    // Ctrl with one of \ ] ^ _
                    RaiseKey('@' + c, modifiers | RawInputModifiers.Control);
                    break;
                default:
                    RaiseKey(c, modifiers);
                    break;
            }
        }

        private void Append(char c)
        {
            if (_pasting)
                AppendPaste(c);
            else if (_pending.Length > 0)
                AppendSequence(c);
            else
                AppendGround(c);
        }

        private void AppendGround(char c)
        {
            if (c is >= ' ' and not Delete)
            {
                _text.Append(c);
                return;
            }

            FlushText();
            if (c == Escape)
                _pending.Append(c);
            else
                RaiseCharacter(c);
        }

        /// <param name="holdHighSurrogate">Keep the first half of a surrogate pair until the second one arrives.</param>
        private void FlushText(bool holdHighSurrogate = false)
        {
            int length = _text.Length;
            if (holdHighSurrogate && length > 0 && char.IsHighSurrogate(_text[^1]))
                length--;
            if (length == 0)
                return;

            string text = _text.ToString(0, length);
            _text.Remove(0, length);
            TextInput?.Invoke(text);
        }

        private void AppendPaste(char c)
        {
            _paste.Append(c);
            if (c != '~' || _paste.Length < PasteEnd.Length ||
                _paste.ToString(_paste.Length - PasteEnd.Length, PasteEnd.Length) != PasteEnd)
                return;

            string text = _paste.ToString(0, _paste.Length - PasteEnd.Length);
            _paste.Clear();
            _pasting = false;
            // Terminals send line breaks as the Enter key does.
            Paste?.Invoke(text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'));
        }

        private void AppendSequence(char c)
        {
            if (_pending.Length > 1 && IsStringStart(_pending[1]))
            {
                AppendString(c);
                return;
            }

            if (c == Escape)
            {
                // Two in a row: the first was the Esc key. A sequence cut short is dropped.
                bool wasEscapeKey = _pending.Length == 1;
                _pending.Clear();
                if (wasEscapeKey)
                    RaiseCharacter(Escape);
                _pending.Append(c);
                return;
            }

            _pending.Append(c);

            if (_pending.Length == 2)
            {
                if (c is '[' or 'O' || IsStringStart(c))
                    return;
                _pending.Clear();
                RaiseCharacter(c, RawInputModifiers.Alt);
                return;
            }

            if (_pending[1] == 'O')
            {
                _pending.Clear();
                DecodeSs3(c);
            }
            else
            {
                AppendCsi(c);
            }

            if (_pending.Length > MaxSequenceLength)
                _pending.Clear();
        }

        /// <summary>Discards a late reply to a query, such as OSC. It ends with BEL or ESC \ and is not a key.</summary>
        private void AppendString(char c)
        {
            bool isAfterEscape = _pending[^1] == Escape;
            if (c == Bell || isAfterEscape && c == '\\')
            {
                _pending.Clear();
            }
            else if (isAfterEscape)
            {
                // Another sequence cuts the string short. Without this, holding Alt+Shift+P, which sends ESC P
                // over and over, would start a string that never ends and swallow all further input.
                _pending.Clear();
                _pending.Append(Escape);
                AppendSequence(c);
            }
            else
            {
                // Only the last character matters, for the ESC \ check.
                _pending.Length = 2;
                _pending.Append(c);
            }
        }

        private void AppendCsi(char c)
        {
            // The Linux virtual console sends F1 to F5 as CSI [ A to CSI [ E.
            if (_pending.Length == 3 && c == '[')
                return;
            if (_pending.Length == 4 && _pending[2] == '[')
            {
                _pending.Clear();
                if (c is >= 'A' and <= 'E')
                    RaiseCsiKey(11 + c - 'A', 1, 1, '~');
                return;
            }

            if (c is < '@' or > '~')
                return;

            string parameters = _pending.ToString(2, _pending.Length - 3);
            _pending.Clear();
            DecodeCsi(parameters, c);
        }

        private void DecodeSs3(char final)
        {
            switch (final)
            {
                case >= 'A' and <= 'F' or 'H' or >= 'P' and <= 'S':
                    RaiseCsiKey(1, 1, 1, final);
                    break;
                case 'M':
                    RaiseCharacter('\r');
                    break;
                case >= 'j' and <= 'y':
                    // The numeric keypad in application mode
                    RaiseCharacter((char)(final - 'j' + '*'));
                    break;
            }
        }

        private void DecodeCsi(string parameters, char final)
        {
            if (final is 'M' or 'm' && parameters.StartsWith('<'))
            {
                int[][] report = ParseParameters(parameters[1..]);
                if (report.Length == 3)
                    Mouse?.Invoke(report[0][0], report[1][0], report[2][0], final == 'm');
                return;
            }

            // Replies to queries carry a private marker or an intermediate character. None of them are keys.
            foreach (char c in parameters)
                if (c is not (>= '0' and <= '9' or ';' or ':'))
                    return;

            int[][] values = ParseParameters(parameters);
            int number = Value(values, 0, 0, 1);
            int modifiers = Value(values, 1, 0, 1);
            int eventType = Value(values, 1, 1, 1);

            switch (final)
            {
                case 'I' or 'O' when parameters.Length == 0:
                    Focus?.Invoke(final == 'I');
                    break;
                case '~' when number == 200:
                    _pasting = true;
                    break;
                case '~' when number == 27 && values.Length == 3:
                    // xterm's modifyOtherKeys
                    RaiseCsiKey(Value(values, 2, 0, 0), modifiers, 1, 'u');
                    break;
                case '~':
                    // rxvt sends Home and End as 7 and 8.
                    number = number switch { 7 => 1, 8 => 4, _ => number };
                    if (number is >= 1 and <= 6 or >= 11 and <= 15 or >= 17 and <= 21 or 23 or 24)
                        RaiseCsiKey(number, modifiers, eventType, final);
                    break;
                case 'u':
                    RaiseCsiKey(number, modifiers, eventType, final, Value(values, 0, 1, 0));
                    break;
                case 'R' when number != 1 || modifiers > 16:
                    // A cursor position report. F3 always has 1 here, and at most 16 for the modifiers. A report
                    // from row 1, columns 1 to 16, is the same bytes as F3.
                    break;
                case >= 'A' and <= 'F' or 'H' or >= 'P' and <= 'S' or 'Z':
                    RaiseCsiKey(number, modifiers, eventType, final);
                    break;
            }
        }

        private void RaiseKey(int keyCode, RawInputModifiers modifiers)
        {
            int value = 1;
            if (modifiers.HasFlag(RawInputModifiers.Shift)) value += 1;
            if (modifiers.HasFlag(RawInputModifiers.Alt)) value += 2;
            if (modifiers.HasFlag(RawInputModifiers.Control)) value += 4;

            RaiseDecoded((keyCode, value, 1, 'u', 0), true);
        }

        private void RaiseCsiKey(int keyCode, int modifiers, int eventType, char terminator, int shiftedKeyCode = 0)
        {
            RaiseDecoded((keyCode, modifiers, eventType, terminator, shiftedKeyCode), !ReportsKeyReleases);
        }

        private void RaiseDecoded(
            (int keyCode, int modifiers, int eventType, char terminator, int shiftedKeyCode) csiEvent,
            bool addRelease)
        {
            (Key key, char character, RawInputModifiers modifiers, bool isDown) =
                VtInputDecoding.DecodeCsiKey(csiEvent);

            KeyInput?.Invoke(key, character, modifiers, isDown);
            if (isDown && addRelease)
                KeyInput?.Invoke(key, character, modifiers, false);
        }

        /// <summary>Parameters separated by ';', each with parts separated by ':'. An empty part is -1.</summary>
        private static int[][] ParseParameters(string parameters)
        {
            return Array.ConvertAll(parameters.Split(';'), parameter =>
                Array.ConvertAll(parameter.Split(':'), part =>
                    int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : -1));
        }

        private static int Value(int[][] values, int parameter, int part, int fallback)
        {
            return parameter < values.Length && part < values[parameter].Length && values[parameter][part] >= 0
                ? values[parameter][part]
                : fallback;
        }
    }
}