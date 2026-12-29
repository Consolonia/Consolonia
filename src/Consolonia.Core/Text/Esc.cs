using System;
using System.Collections.Generic;
using System.Text;
using Avalonia.Media;

namespace Consolonia.Core.Text
{
    /// <summary>
    ///     ANSI escape definitions and utility methods.
    /// </summary>
    public static class Esc
    {
        // Control
        public const string EndOfText = "\u0003";
        public const string EndOfTransmission = "\u0004";

        // style modifiers
        public const string Reset = "\u001b[0m";

        // Sets the terminal's default background color (SGR 49) instead of an explicit color.
        public const string DefaultBackground = "\u001b[49m";
        public const string Normal = "\u001b[22m";
        public const string Bold = "\u001b[1m";
        public const string Dim = "\u001b[2m";

        // text decorations
        public const string Italic = "\u001b[3m";
        public const string NoItalic = "\u001b[23m";
        public const string Underline = "\u001b[4m";

        // Plain underline first, as a fallback for terminals without 4:n support.
        public const string DoubleUnderline = Underline + "\u001b[4:2m";
        public const string DottedUnderline = Underline + "\u001b[4:4m";
        public const string DashedUnderline = Underline + "\u001b[4:5m";
        public const string NoUnderline = "\u001b[24m";
        public const string Strikethrough = "\u001b[9m";
        public const string NoStrikethrough = "\u001b[29m";

        // screen buffer
        public const string EnableAlternateBuffer = "\u001b[?1049h";
        public const string DisableAlternateBuffer = "\u001b[?1049l";
        public const string ClearScreen = "\u001b[2J";

        // cursor
        public const string HideCursor = "\u001b[?25l";
        public const string ShowCursor = "\u001b[?25h";

        // cursor shape
        public const string BlinkingBlockCursor = "\u001b[1 q";
        public const string SteadyBlockCursor = "\u001b[2 q";
        public const string BlinkingUnderlineCursor = "\u001b[3 q";
        public const string SteadyUnderlineCursor = "\u001b[4 q";
        public const string BlinkingBarCursor = "\u001b[5 q";
        public const string SteadyBarCursor = "\u001b[6 q";

        // bracketed 
        public const string EnableBracketedPasteMode = "\u001b[?2004h";
        public const string DisableBracketedPasteMode = "\u001b[?2004l";

        // Focus reports: "CSI I" when the terminal gains focus, "CSI O" when it loses it.
        public const string EnableFocusReports = "\u001b[?1004h";
        public const string DisableFocusReports = "\u001b[?1004l";

        // mouse tracking

        // Normal Mouse tracking
        // Mouse button press and release not movement
        public const string EnableMouseButtons = "\u001b[?1000h";
        public const string DisableMouseButtons = "\u001b[?1000l";

        // Button-Event Mouse Tracking
        // Button Press/Release and mouse motion while button is pressed
        public const string EnableMouseButtonAndMove = "\u001b[?1002h";
        public const string DisableMouseButtonAndMove = "\u001b[?1002l";

        // Any-event mouse tracking
        // reports all mouse motions and button events regardless of button state
        public const string EnableAllMouseEvents = "\u001b[?1003h";
        public const string DisableAllMouseEvents = "\u001b[?1003l";

        // SGR Extended Mouse  Mode
        // The SGR (Select Graphic Rendition) Extended mouse mode is is a modern
        // protocol for reporting mouse events in terminal emulators. It covercomes limitations
        // of folder mouse modes
        public const string EnableExtendedMouseTracking = "\u001b[?1006h";
        public const string DisableExtendedMouseTracking = "\u001b[?1006l";

        // Enables CSI u encoding for keyboard events: CSI keycode ; modifiers u
        // Flags: 1 = Disambiguate escape codes
        //        2 = Report event types (press/repeat/release)
        //        4 = Report alternate keys (shifted key, e.g. '!' for Shift+1, as CSI keycode:shifted u)
        //        8 = Report all keys as escape codes (required to get bare-modifier events, e.g. solo Alt)
        public const string EnableKittyKeyboard = "\u001b[>15u";
        public const string DisableKittyKeyboard = "\u001b[<u";

        // Query current progressive enhancement flags. A terminal supporting the
        // Kitty keyboard protocol will reply with "CSI ? <flags> u".
        public const string QueryKittyKeyboardFlags = "\u001b[?u";

        // Queries Primary Device Attributes (DA1). Reply: "CSI ? <class> ; <feature> ; ... c".
        // Feature 4 means sixel graphics support.
        public const string RequestDeviceAttributes = "\u001b[c";

        // Kitty graphics protocol query. It sends a 1x1 RGB image with a=q (query only).
        // A terminal with the protocol replies "APC _Gi=31;OK ST" and does not store the image.
        // Other terminals ignore it.
        public const string QueryKittyGraphics = "\u001b_Gi=31,s=1,v=1,a=q,t=d,f=24;AAAA\u001b\\";

        // DECRQM for DEC private mode 2026. Reply: "CSI ? 2026 ; <state> $ y".
        // State 1, 2 or 3 means synchronized output is supported. 0 means the mode is unknown,
        // and 4 means it is permanently off.
        public const string RequestSynchronizedOutputMode = "\u001b[?2026$p";

        // Synchronized output. The terminal does not repaint between begin and end. So a frame that
        // arrives in several chunks is shown all at once, without tearing.
        public const string BeginSynchronizedUpdate = "\u001b[?2026h";
        public const string EndSynchronizedUpdate = "\u001b[?2026l";

        // DECRQM for DEC private mode 1016. Reply: "CSI ? 1016 ; <state> $ y", where state 1, 2 or
        // 3 means the terminal can report the mouse in pixels and 0 means the mode is unknown.
        public const string RequestSgrPixelsMouseMode = "\u001b[?1016$p";

        // SGR-Pixels mouse mode: the same reports as SGR extended mouse mode (1006), but carrying
        // the pointer's position in pixels instead of cells, so it can be placed within a cell.
        public const string EnableSgrPixelsMouse = "\u001b[?1016h";
        public const string DisableSgrPixelsMouse = "\u001b[?1016l";

        // win32-input-mode: asks the Windows console to deliver each key as
        // "CSI Vk ; Sc ; Uc ; Kd ; Cs ; Rc _" to a program reading virtual terminal input, rather
        // than as the plain VT text it would otherwise turn the key into.
        public const string EnableWin32InputMode = "\u001b[?9001h";
        public const string DisableWin32InputMode = "\u001b[?9001l";

        /// <summary>
        ///     XTVERSION: asks the terminal its name and version, answered <c>DCS &gt; | text ST</c>.
        /// </summary>
        public const string QueryTerminalVersion = "\u001b[>q";

        /// <summary>Kitty pointer shapes (OSC 22): give the pointer back to the terminal's own choice.</summary>
        public const string ResetPointerShape = "\u001b]22;\u001b\\";

        // move cursor
        public static string MoveCursorUp(int n)
        {
            return $"\u001b[{n}A";
        }

        public static string MoveCursorDown(int n)
        {
            return $"\u001b[{n}B";
        }

        public static string MoveCursorRight(int n)
        {
            return $"\u001b[{n}C";
        }

        public static string MoveCursorLeft(int n)
        {
            return $"\u001b[{n}D";
        }

        public static string SetCursorPosition(int x, int y)
        {
            return $"\u001b[{y + 1};{x + 1}f";
        }

        public static string Foreground(object color)
        {
            return color switch
            {
                ConsoleColor consoleColor => Foreground(consoleColor),
                Color rgbColor => Foreground(rgbColor),
                _ => throw new ArgumentException("Invalid color type")
            };
        }

        public static string Foreground(ConsoleColor color)
        {
            int ansiCode = GetAnsiCode(color);
            return ansiCode < 8
                ?
                // Standard colors
                $"\x1b[{30 + ansiCode}m"
                :
                // Bright colors
                $"\x1b[{90 + (ansiCode - 8)}m";
        }

        public static string Background(object color)
        {
            return color switch
            {
                ConsoleColor consoleColor => Background(consoleColor),
                Color rgbColor => Background(rgbColor),
                _ => throw new ArgumentException("Invalid color type")
            };
        }

        public static string Background(ConsoleColor color)
        {
            int ansiCode = GetAnsiCode(color);
            return ansiCode < 8
                ?
                // Standard colors
                $"\x1b[{40 + ansiCode}m"
                :
                // Bright colors
                $"\x1b[{100 + (ansiCode - 8)}m";
        }

        public static int GetAnsiCode(ConsoleColor color)
        {
            return color switch
            {
                ConsoleColor.Black => 0,
                ConsoleColor.DarkRed => 1,
                ConsoleColor.DarkGreen => 2,
                ConsoleColor.DarkYellow => 3,
                ConsoleColor.DarkBlue => 4,
                ConsoleColor.DarkMagenta => 5,
                ConsoleColor.DarkCyan => 6,
                ConsoleColor.Gray => 7,
                ConsoleColor.DarkGray => 8,
                ConsoleColor.Red => 9,
                ConsoleColor.Green => 10,
                ConsoleColor.Yellow => 11,
                ConsoleColor.Blue => 12,
                ConsoleColor.Magenta => 13,
                ConsoleColor.Cyan => 14,
                ConsoleColor.White => 15,
                _ => 7 // Default to white if unknown
            };
        }

        public static string Foreground(Color color)
        {
            return Foreground(color.R, color.G, color.B);
        }

        public static string Foreground(byte red, byte green, byte blue)
        {
            return $"\u001b[38;2;{red};{green};{blue}m";
        }

        public static string Background(Color color)
        {
            return Background(color.R, color.G, color.B);
        }

        public static string Background(byte red, byte green, byte blue)
        {
            return $"\u001b[48;2;{red};{green};{blue}m";
        }

        public static string SetWindowTitle(string title)
        {
            return $"\u001b]0;{title}\u0007";
        }

        /// <summary>
        ///     OSC 52: put <paramref name="text" /> on the terminal's clipboard, which is the clipboard of the
        ///     machine the terminal runs on, even when the application runs over SSH.
        /// </summary>
        public static string SetClipboard(string text)
        {
            return $"\u001b]52;c;{Convert.ToBase64String(Encoding.UTF8.GetBytes(text))}\u001b\\";
        }

        /// <summary>
        ///     Kitty pointer shapes (OSC 22): set the mouse pointer to a CSS cursor name.
        /// </summary>
        public static string SetPointerShape(string shape)
        {
            return $"\u001b]22;{shape}\u001b\\";
        }

        /// <summary>
        ///     Kitty pointer shapes (OSC 22): ask which of <paramref name="shapes" /> the terminal has.
        ///     It answers <c>OSC 22 ; 1,0,... ST</c>, one flag per name; a terminal without the
        ///     protocol does not answer at all.
        /// </summary>
        public static string QueryPointerShapes(IEnumerable<string> shapes)
        {
            return $"\u001b]22;?{string.Join(',', shapes)}\u001b\\";
        }
    }
}