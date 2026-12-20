using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Consolonia.Controls;
using Consolonia.Core.Helpers.InputProcessing;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;
using Consolonia.Core.Text;
using Unix.Terminal;

namespace Consolonia.PlatformSupport
{
    public partial class CursesConsole
    {
        private bool _isKittyKeyboardEnabled;

        private void TryToSupportKitty()
        {
            if (QueryIsKittyKeyboardProtocol())
            {
                WriteText(Esc.EnableKittyKeyboard);
                _isKittyKeyboardEnabled = true;

                Capabilities |= ConsoleCapabilities.SupportsAltSolo;

                // Kitty terminals support SGR mouse tracking directly
                // Enable it even if ncurses couldn't set it up
                if (!Capabilities.HasFlag(ConsoleCapabilities.SupportsMouseMove))
                {
                    WriteText(Esc.EnableAllMouseEvents);
                    WriteText(Esc.EnableExtendedMouseTracking);
                    Capabilities |= ConsoleCapabilities.SupportsMouseButtons | ConsoleCapabilities.SupportsMouseMove;
                    DetectSupportsMouseCursor();
                }
            }

            return;

            bool QueryIsKittyKeyboardProtocol()
            {
                if (IsTtyTerminal())
                    return false;

                // todo: this detetion is written by Claude Sonnet. In my opinion this is complete shitcode which can collapse.
                // todo: also we timeout-driven approach we can fail so easily in general. From this todo lets propose a variable for kitty detection to kitty developers
                try
                {
                    WriteText(Esc.QueryKittyKeyboardFlags);
                    WriteText(Esc.RequestDeviceAttributes); // sentinel: every terminal answers DA1
                    Flush(); // the queries must actually reach the terminal, otherwise it never responds

                    // Read on to the sentinel (Device Attributes) answer even once the kitty
                    // answer is in: left unread, it would end the pointer shape probe that
                    // follows before that probe's own answers arrive, and they would reach the
                    // input reader as keys. Supported only if the kitty answer came before it.
                    return KittySupportAnswerRegex().IsMatch(ReadAnswersUntilDeviceAttributes());
                }
                finally
                {
                    Curses.timeout(NoInputTimeout);
                }
            }
        }

        private IEnumerable<IMatcher<(int, int)>> TryGetKittyMatchers()
        {
            if (!_isKittyKeyboardEnabled)
                yield break;

            // CSI sequences (CSI u, CSI letter, CSI tilde)
            yield return new SafeLockMatcher(
                new CsiKeyboardMatcher<int>(HandleCsiKeyboardEvent, cp => new Rune(cp)), 0, 0, 0);

            // SGR extended mouse sequences (ESC [ &lt; button ; x ; y M/m)
            yield return new SafeLockMatcher(
                new SgrMouseMatcher<int>(HandleSgrMouseEvent, cp => new Rune(cp)), 0, 0, 0);
        }

        private void HandleCsiKeyboardEvent((int keyCode,
            int modifiers,
            int eventType,
            char terminator,
            int shiftedKeyCode) csiEvent)
        {
            (Key key, char character, RawInputModifiers rawModifiers, bool isDown) =
                VtInputDecoding.DecodeCsiKey(csiEvent);

            DispatchInputAsyncWait(() =>
            {
                RaiseKeyPress(key, character, rawModifiers, isDown, (ulong)Environment.TickCount64);
            });
        }

        private void HandleSgrMouseEvent((int button, int x, int y, bool isRelease) mouseEvent)
        {
            // SGR mouse coordinates are 1-based, and in pixels under SGR-Pixels
            Point point = _pixelMouse
                ? PixelToCell(mouseEvent.x, mouseEvent.y)
                : new Point(mouseEvent.x - 1, mouseEvent.y - 1);

            (RawPointerEventType type, Point at, Vector? wheelDelta, RawInputModifiers modifiers) =
                VtInputDecoding.DecodeSgrMouse(mouseEvent.button, mouseEvent.isRelease, point, ref _moveModifers);
            RaiseMouseEvent(type, at, wheelDelta, modifiers);
        }

        [GeneratedRegex(@"\x1b\[\?[0-9]*u")]
        private static partial Regex KittySupportAnswerRegex();

        [GeneratedRegex(@"\x1b\[\?[0-9;]*c")]
        private static partial Regex KittyDeviceAttributesAnswerRegex();
    }
}