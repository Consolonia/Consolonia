// DUPFINDER_ignore

using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Consolonia.Controls;
using Consolonia.Controls.Brushes;
using Consolonia.Core.Drawing;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using NUnit.Framework;

#pragma warning disable CA1305 // Specify IFormatProvider

namespace Consolonia.Core.Tests.WithLifetimeFixture
{
    [TestFixture]
    public sealed class DrawingContextImplTests : IDisposable
    {
        [SetUp]
        public void Setup()
        {
            AvaloniaLocator.CurrentMutable.Bind<IConsoleCapabilities>().ToConstant(new MockConsoleCapabilities
                { Capabilities = ConsoleCapabilities.SupportsComplexEmoji });

            _consoleTopLevelImpl = new ConsoleWindowImpl();
            _buffer = _consoleTopLevelImpl.PixelBuffer;
            _dc = new DrawingContextImpl(_consoleTopLevelImpl, null);
        }

        [TearDown]
        public void TearDown()
        {
            _consoleTopLevelImpl?.Dispose();
            _consoleTopLevelImpl = null;
        }

        private ConsoleWindowImpl _consoleTopLevelImpl;
        private PixelBuffer _buffer;
        private DrawingContextImpl _dc;

        [Test]
        public void BufferInitialized()
        {
            ArgumentNullException.ThrowIfNull(Application.Current.ApplicationLifetime);

            for (ushort y = 0; y < _buffer.Height; y++)
            for (ushort x = 0; x < _buffer.Width; x++)
            {
                Pixel pixel = _buffer[x, y];
                Assert.IsTrue(pixel.Width == 1);
                Assert.IsTrue(pixel.Foreground.Symbol.Character == ' ');
                Assert.IsTrue(pixel.Foreground.Color == Colors.Transparent);
                Assert.IsTrue(pixel.Background.Color == Colors.Transparent);
            }
        }

        [Test]
        public void DrawText()
        {
            for (ushort x = 1; x < 6; x++) DrawText(_dc, x, 2, x.ToString(), Brushes.White);
            for (ushort x = 1; x < 6; x++)
            {
                Assert.IsTrue(_buffer[x, 2].Width == 1);
                Assert.IsTrue(_buffer[x, 2].Foreground.Symbol.Character == x.ToString()[0]);
            }
        }

        [Test]
        public void GlyphRunBuiltFromTheCharacterMapDrawsItsText()
        {
            // #747. A glyph run built from CharacterToGlyphMap rather than the shaper -- what a terminal's
            // fast path and Avalonia's diagnostics overlay do. The map once gave every character glyph 1, which
            // the renderer resolved to whatever had been shaped second, so every cell drew the same character.
            // Shaping something first is what made that visible.
            DrawText(_dc, 0, 0, "0", Brushes.White);
            DrawText(_dc, 1, 0, "x", Brushes.White);

            const string text = "Hello, world ─ é 中";
            DrawFromCharacterMap(_dc, 0, 1, text, Brushes.White);

            ushort x = 0;
            foreach (char c in text)
            {
                Assert.AreEqual(c, _buffer[x, 1].Foreground.Symbol.Character, $"cell {x}");
                x += _buffer[x, 1].Width;
            }
        }

        [Test]
        public void GlyphRunBuiltFromGlyphIndicesAloneGetsAdvancesAndDraws()
        {
            // The public GlyphRun constructor that takes only glyph indices asks the font tables for advances.
            // With maxp saying two glyphs, glyph 0x48 ('H') was out of range, every advance came back zero, and the
            // run drew nothing.
            if (!FontManager.Current.TryGetGlyphTypeface(Typeface.Default, out GlyphTypeface typeface))
                throw new InvalidOperationException("Could not get GlyphTypeface");

            const string text = "Hello ─";
            ushort[] indices = text.Select(c =>
            {
                Assert.IsTrue(typeface.CharacterToGlyphMap.TryGetGlyph(c, out ushort glyph), $"'{c}' not in the map");
                return glyph;
            }).ToArray();

            var glyphRun = new GlyphRun(typeface, 1, text.AsMemory(), indices);
            Assert.That(glyphRun.GlyphInfos.Select(g => g.GlyphAdvance), Is.All.EqualTo(1d));
            // hmtx carries a bearing for every glyph maxp counts, so reading one stays inside the table.
            Assert.IsTrue(typeface.TryGetGlyphMetrics(indices[^1], out GlyphMetrics metrics));
            Assert.AreEqual(1, metrics.Width);

            SetOrigin(_dc, 0, 0);
            IGlyphRunImpl glyphRunImpl = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>()
                .CreateGlyphRun(typeface, 1, glyphRun.GlyphInfos, default);
            _dc.DrawGlyphRun(Brushes.White, glyphRunImpl);

            for (ushort x = 0; x < text.Length; x++)
                Assert.AreEqual(text[x], _buffer[x, 0].Foreground.Symbol.Character, $"cell {x}");
        }

        [Test]
        public void GlyphRunFromTheCharacterMapKeepsEveryGlyphBelowTheGlyphCount()
        {
            // The cmap once mapped U+FFFF to glyph 0xFFFF, one past maxp's 16-bit count. Avalonia then rejected the
            // advance lookup for the whole run, so the A and B beside it lost their advances and drew nothing too.
            if (!FontManager.Current.TryGetGlyphTypeface(Typeface.Default, out GlyphTypeface typeface))
                throw new InvalidOperationException("Could not get GlyphTypeface");

            const string text = "A\uFFFFB";
            ushort[] indices = text.Select(c =>
            {
                typeface.CharacterToGlyphMap.TryGetGlyph(c, out ushort glyph);
                return glyph;
            }).ToArray();
            Assert.That(indices, Is.All.LessThan(typeface.GlyphCount));

            var glyphRun = new GlyphRun(typeface, 1, text.AsMemory(), indices);
            Assert.That(glyphRun.GlyphInfos.Select(g => g.GlyphAdvance), Is.All.EqualTo(1d));

            SetOrigin(_dc, 0, 0);
            IGlyphRunImpl glyphRunImpl = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>()
                .CreateGlyphRun(typeface, 1, glyphRun.GlyphInfos, default);
            _dc.DrawGlyphRun(Brushes.White, glyphRunImpl);

            Assert.AreEqual('A', _buffer[0, 0].Foreground.Symbol.Character);
            Assert.AreEqual('B', _buffer[2, 0].Foreground.Symbol.Character);
        }

        [Test]
        public void TheShaperAndTheCharacterMapNumberAGlyphAlike()
        {
            var textShaper = AvaloniaLocator.Current.GetService<ITextShaperImpl>();
            if (!FontManager.Current.TryGetGlyphTypeface(Typeface.Default, out GlyphTypeface typeface))
                throw new InvalidOperationException("Could not get GlyphTypeface");

            foreach (string text in new[] { "A", "é", "─", "中", "\uE0B0" })
            {
                ShapedBuffer shaped =
                    textShaper.ShapeText(text.AsMemory(),
                        new TextShaperOptions(typeface, typeface.Metrics.DesignEmHeight));

                Assert.IsTrue(typeface.CharacterToGlyphMap.TryGetGlyph(text[0], out ushort mapped), text);
                Assert.AreEqual(mapped, shaped[0].GlyphIndex, text);
            }
        }

        [Test]
        public void GraphemesTheCharacterMapCannotNumberStillDraw()
        {
            // Above the BMP, so interned by the shaper and never in the map.
            DrawText(_dc, 0, 0, "👍", Brushes.White);

            // The buffer may append U+FE0F to ask for emoji presentation; the grapheme is what matters.
            StringAssert.StartsWith("👍", _buffer[0, 0].Foreground.Symbol.Complex);
        }

        [Test]
        public void DrawSingleWide()
        {
            for (ushort x = 0; x < 10; x++) DrawText(_dc, x, 1, x.ToString(), Brushes.White);
            DrawText(_dc, 5, 1, "X", Brushes.Blue);
            for (ushort x = 0; x < 10; x++)
                if (x == 5)
                {
                    Assert.IsTrue(_buffer[x, 1].Width == 1);
                    Assert.IsTrue(_buffer[x, 1].Foreground.Symbol.Character == 'X');
                    Assert.IsTrue(_buffer[x, 1].Foreground.Color == Colors.Blue);
                }
                else
                {
                    Assert.IsTrue(_buffer[x, 1].Width == 1);
                    Assert.IsTrue(_buffer[x, 1].Foreground.Symbol.Character == x.ToString()[0]);
                }
        }

        [Test]
        public void DrawDoubleWide()
        {
            for (ushort x = 0; x < 10; x++) DrawText(_dc, x, 0, x.ToString(), Brushes.White);
            DrawText(_dc, 5, 0, "🏳️‍🌈", Brushes.Blue);
            for (ushort x = 0; x < 10; x++)
            {
                Pixel pixel = _buffer[x, 0];
                if (x == 5)
                {
                    Assert.IsTrue(pixel.Width == 2);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == char.MinValue);
                    Assert.IsTrue(pixel.Foreground.Symbol.Complex == "🏳️‍🌈");
                    Assert.IsTrue(pixel.Foreground.Color == Colors.Blue);
                }
                else if (x == 6)
                {
                    Assert.IsTrue(pixel.Width == 0);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == 0);
                }
                else
                {
                    Assert.IsTrue(pixel.Width == 1);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == x.ToString()[0]);
                }
            }
        }

        [Test]
        public void DrawOverDoubleWideFirstChar()
        {
            for (ushort x = 0; x < 10; x++) DrawText(_dc, x, 0, x.ToString(), Brushes.White);
            DrawText(_dc, 5, 0, "🏳️‍🌈", Brushes.Blue);
            DrawText(_dc, 5, 0, "X", Brushes.Red);
            for (ushort x = 0; x < 10; x++)
            {
                Pixel pixel = _buffer[x, 0];
                if (x == 5)
                {
                    Assert.IsTrue(pixel.Width == 1);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == 'X');
                    Assert.IsTrue(pixel.Foreground.Color == Colors.Red);
                }
                else if (x == 6)
                {
                    Assert.IsTrue(pixel.Width == 0);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == 0);
                }
                else
                {
                    Assert.IsTrue(pixel.Width == 1);
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == x.ToString()[0]);
                }
            }
        }

        [Test]
        public void DrawOverDoubleWideSecondChar()
        {
            for (ushort x = 0; x < 10; x++) DrawText(_dc, x, 0, x.ToString(), Brushes.White);
            DrawText(_dc, 5, 0, "🏳️‍🌈", Brushes.Blue);
            DrawText(_dc, 6, 0, "X", Brushes.Red);
            for (ushort x = 0; x < 10; x++)
            {
                Pixel pixel = _buffer[x, 0];
                if (x == 5)
                {
                    Assert.IsTrue(pixel.Width == 2,
                        $"[{x},0] Expected wide character with width 2 at position {x}");
                    Assert.IsTrue(pixel.Foreground.Symbol.Complex == "🏳️‍🌈",
                        $"[{x},0] Expected emoji '🏳️‍🌈' to remain at position {x} after drawing 'X' at position 6");
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == char.MinValue,
                        $"[{x},0] Expected Character to be char.MinValue for complex emoji at position {x}");
                    Assert.IsTrue(pixel.Foreground.Color == Colors.Blue,
                        $"[{x},0] Expected foreground color to be Blue at position {x} (wide char was overwritten by next position)");
                }
                else if (x == 6)
                {
                    Assert.IsTrue(pixel.Width == 1,
                        $"[{x},0] Expected single-width character at position {x} after overwriting second cell of wide character");
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == 'X',
                        $"[{x},0] Expected 'X' character at position {x}");
                    Assert.IsNull(pixel.Foreground.Symbol.Complex,
                        $"[{x},0] Expected Complex to be null for simple character 'X' at position {x}");
                    Assert.IsTrue(pixel.Foreground.Color == Colors.Red,
                        $"[{x},0] Expected Red color at position {x} for 'X' character");
                }
                else
                {
                    Assert.IsTrue(pixel.Width == 1,
                        $"[{x},0] Expected single-width character at position {x}");
                    Assert.IsTrue(pixel.Foreground.Symbol.Character == x.ToString()[0],
                        $"[{x},0] Expected digit '{x}' at position {x}");
                    Assert.IsNull(pixel.Foreground.Symbol.Complex,
                        $"[{x},0] Expected Complex to be null for simple digit at position {x}");
                }
            }
        }

        [Test]
        public void DrawTabText()
        {
            DrawText(_dc, 0, 0, "A\tB", Brushes.White);
            Assert.IsTrue(_buffer[0, 0].Foreground.Symbol.Character == 'A');
            for (ushort i = 1; i < 5; i++)
                Assert.IsTrue(_buffer[i, 0].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[5, 0].Foreground.Symbol.Character == 'B');
        }

        [Test]
        public void DrawTabTextClippedStart()
        {
            DrawText(_dc, 0, 0, "xxxxxxxxxx", Brushes.White);

            for (ushort x = 0; x < 10; x++)
                Assert.IsTrue(_buffer[x, 0].Foreground.Symbol.Character == 'x');

            _dc.PushClip(new Rect(2, 0, 10, 1));
            DrawText(_dc, 0, 0, "A\tB", Brushes.White);
            Assert.IsTrue(_buffer[0, 0].Foreground.Symbol.Character == 'x');
            Assert.IsTrue(_buffer[1, 0].Foreground.Symbol.Character == 'x');
            for (ushort i = 2; i < 5; i++)
                Assert.IsTrue(_buffer[i, 0].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[5, 0].Foreground.Symbol.Character == 'B');
            Assert.IsTrue(_buffer[6, 0].Foreground.Symbol.Character == 'x');
        }

        [Test]
        public void DrawTabTextClippedEnd()
        {
            DrawText(_dc, 0, 0, "xxxxxxxxxx", Brushes.White);

            for (ushort x = 0; x < 10; x++)
                Assert.IsTrue(_buffer[x, 0].Foreground.Symbol.Character == 'x');

            _dc.PushClip(new Rect(0, 0, 3, 1));
            DrawText(_dc, 0, 0, "A\tB", Brushes.White);
            Assert.IsTrue(_buffer[0, 0].Foreground.Symbol.Character == 'A');
            Assert.IsTrue(_buffer[1, 0].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[2, 0].Foreground.Symbol.Character == ' ');
            for (ushort i = 3; i < 10; i++)
                Assert.IsTrue(_buffer[i, 0].Foreground.Symbol.Character == 'x');
        }


        [Test]
        public void DrawLineStrikethrough()
        {
            DrawText(_dc, 1, 0, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 0);
            _dc.DrawLine(new Pen(Brushes.White, DrawingContextImpl.StrikethroughThickness), new Point(0, 0),
                new Point(6, 0));
            Assert.IsTrue(_buffer[0, 0].Foreground.TextDecoration == null);
            Assert.IsTrue(_buffer[1, 0].Foreground.TextDecoration == PixelTextDecoration.Strikethrough);
            Assert.IsTrue(_buffer[2, 0].Foreground.TextDecoration == PixelTextDecoration.Strikethrough);
            Assert.IsTrue(_buffer[3, 0].Foreground.TextDecoration == PixelTextDecoration.Strikethrough);
            Assert.IsTrue(_buffer[4, 0].Foreground.TextDecoration == PixelTextDecoration.Strikethrough);
            Assert.IsTrue(_buffer[5, 0].Foreground.TextDecoration == PixelTextDecoration.Strikethrough);
            Assert.IsTrue(_buffer[6, 0].Foreground.TextDecoration == null);
        }

        [Test]
        public void DrawLineUnderline()
        {
            DrawText(_dc, 1, 1, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 1);
            _dc.DrawLine(new Pen(Brushes.White, DrawingContextImpl.UnderlineThickness), new Point(0, 0),
                new Point(6, 0));
            Assert.IsTrue(_buffer[0, 1].Foreground.TextDecoration == null);
            Assert.IsTrue(_buffer[1, 1].Foreground.TextDecoration == PixelTextDecoration.Underline);
            Assert.IsTrue(_buffer[2, 1].Foreground.TextDecoration == PixelTextDecoration.Underline);
            Assert.IsTrue(_buffer[3, 1].Foreground.TextDecoration == PixelTextDecoration.Underline);
            Assert.IsTrue(_buffer[4, 1].Foreground.TextDecoration == PixelTextDecoration.Underline);
            Assert.IsTrue(_buffer[5, 1].Foreground.TextDecoration == PixelTextDecoration.Underline);
            Assert.IsTrue(_buffer[6, 1].Foreground.TextDecoration == null);
        }

        [TestCase(new double[] { 0, 2 }, PixelTextDecoration.DottedUnderline)]
        [TestCase(new double[] { 1, 1 }, PixelTextDecoration.DottedUnderline)]
        [TestCase(new double[] { 3, 2 }, PixelTextDecoration.DashedUnderline)]
        public void DrawLineUnderlineWithDashArray(double[] dashes, PixelTextDecoration expected)
        {
            DrawText(_dc, 1, 1, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 1);
            _dc.DrawLine(new Pen(Brushes.White, DrawingContextImpl.UnderlineThickness, new DashStyle(dashes, 0)),
                new Point(0, 0), new Point(6, 0));
            for (ushort x = 1; x <= 5; x++) Assert.AreEqual(expected, _buffer[x, 1].Foreground.TextDecoration);
        }

        [Test]
        public void DrawLineUnderlineTwiceIsDouble()
        {
            DrawText(_dc, 1, 1, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 1);
            var pen = new Pen(Brushes.White, DrawingContextImpl.UnderlineThickness);
            _dc.DrawLine(pen, new Point(0, 0), new Point(6, 0));
            Assert.AreEqual(PixelTextDecoration.Underline, _buffer[1, 1].Foreground.TextDecoration);
            _dc.DrawLine(pen, new Point(0, 0), new Point(6, 0));
            for (ushort x = 1; x <= 5; x++)
                Assert.AreEqual(PixelTextDecoration.DoubleUnderline, _buffer[x, 1].Foreground.TextDecoration);
        }

        [Test]
        public void DrawLineUnderlineAfterNewGlyphRunIsSingle()
        {
            var pen = new Pen(Brushes.White, DrawingContextImpl.UnderlineThickness);
            DrawText(_dc, 1, 1, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 1);
            _dc.DrawLine(pen, new Point(0, 0), new Point(6, 0));

            // Redrawn glyphs keep the old underline; that must not count as a second one.
            DrawText(_dc, 1, 1, "hello", Brushes.Blue);
            SetOrigin(_dc, 1, 1);
            _dc.DrawLine(pen, new Point(0, 0), new Point(6, 0));
            for (ushort x = 1; x <= 5; x++)
                Assert.AreEqual(PixelTextDecoration.Underline, _buffer[x, 1].Foreground.TextDecoration);
        }


        [Test]
        public void DrawHorizontalLine()
        {
            SetOrigin(_dc, 1, 1);
            _dc.DrawLine(new Pen(Brushes.White), new Point(0, 0), new Point(4, 0));
            for (ushort x = 0; x <= 6; x++)
                if (x == 0 || x == 6)
                {
                    Assert.IsTrue(_buffer[x, 1].Foreground.Symbol.Character == ' ');
                    Assert.IsNull(_buffer[x, 1].Foreground.Symbol.Complex);
                    Assert.IsTrue(_buffer[x, 1].Foreground.Color == Colors.Transparent);
                }
                else
                {
                    Assert.IsTrue(_buffer[x, 1].Foreground.Symbol.Character == '─');
                    Assert.IsNull(_buffer[x, 1].Foreground.Symbol.Complex);
                    Assert.IsTrue(_buffer[x, 1].Foreground.Color == Colors.White);
                }
        }

        [Test]
        public void DrawVerticalLine()
        {
            SetOrigin(_dc, 1, 1);

            _dc.DrawLine(new Pen(Brushes.White), new Point(0, 0), new Point(0, 4));
            for (ushort y = 0; y <= 6; y++)
                if (y == 0 || y == 6)
                {
                    Assert.IsTrue(_buffer[1, y].Foreground.Symbol.Character == ' ');
                    Assert.IsNull(_buffer[1, y].Foreground.Symbol.Complex);
                    Assert.IsTrue(_buffer[1, y].Foreground.Color == Colors.Transparent);
                }
                else
                {
                    Assert.IsTrue(_buffer[1, y].Foreground.Symbol.Character == '│');
                    Assert.IsNull(_buffer[1, y].Foreground.Symbol.Complex);
                    Assert.IsTrue(_buffer[1, y].Foreground.Color == Colors.White);
                }
        }

        [Test]
        public void DrawLinesCrossingMakeCross()
        {
            SetOrigin(_dc, 1, 1);
            for (int y = 0; y < 5; y += 2)
                _dc.DrawLine(new Pen(Brushes.White), new Point(0, y), new Point(4, y));

            for (int x = 0; x < 5; x += 2)
                _dc.DrawLine(new Pen(Brushes.White), new Point(x, 0), new Point(x, 4));

            // line 1
            Assert.IsTrue(_buffer[1, 1].Foreground.Symbol.Character == '┌');
            Assert.IsTrue(_buffer[2, 1].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[3, 1].Foreground.Symbol.Character == '┬');
            Assert.IsTrue(_buffer[4, 1].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[5, 1].Foreground.Symbol.Character == '┐');

            // line 2 
            Assert.IsTrue(_buffer[1, 2].Foreground.Symbol.Character == '│');
            Assert.IsTrue(_buffer[2, 2].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[3, 2].Foreground.Symbol.Character == '│');
            Assert.IsTrue(_buffer[4, 2].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[5, 2].Foreground.Symbol.Character == '│');

            // line 3
            Assert.IsTrue(_buffer[1, 3].Foreground.Symbol.Character == '├');
            Assert.IsTrue(_buffer[2, 3].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[3, 3].Foreground.Symbol.Character == '┼');
            Assert.IsTrue(_buffer[4, 3].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[5, 3].Foreground.Symbol.Character == '┤');


            // line 4
            Assert.IsTrue(_buffer[1, 4].Foreground.Symbol.Character == '│');
            Assert.IsTrue(_buffer[2, 4].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[3, 4].Foreground.Symbol.Character == '│');
            Assert.IsTrue(_buffer[4, 4].Foreground.Symbol.Character == ' ');
            Assert.IsTrue(_buffer[5, 4].Foreground.Symbol.Character == '│');

            // line 5
            Assert.IsTrue(_buffer[1, 5].Foreground.Symbol.Character == '└');
            Assert.IsTrue(_buffer[2, 5].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[3, 5].Foreground.Symbol.Character == '┴');
            Assert.IsTrue(_buffer[4, 5].Foreground.Symbol.Character == '─');
            Assert.IsTrue(_buffer[5, 5].Foreground.Symbol.Character == '┘');
        }

        [Test]
        public void DrawSolidRectangle()
        {
            SetOrigin(_dc, 1, 1);
            // NOTE: Rect in avalonia has interesting semantics
            // Left and Top are INCLUSIVE
            // Right and Bottom are EXCLUSIVE.
            // So width=3 and height=3 means pixels at 0,1,2 even though Right = 4 and Bottom = 4
            // Bottom and Right cells should NOT be drawn into.
            int width = 3;
            int height = 3;
            int left = 1;
            int top = 1;
            int right = left + width;
            int bottom = top + height;
            _dc.DrawRectangle(Brushes.Blue, null, new Rect(0, 0, width, height));

            for (ushort y = 0; y <= bottom; y++)
            for (ushort x = 0; x <= right; x++)
                if (x == 0)
                {
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}] Expected empty char outside left border");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent foreground color outside left border");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent background color outside left border");
                }
                else if (y == 0)
                {
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}] Expected empty char outside top border");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent foreground color outside top border");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent background color outside top border");
                }
                else if (x >= right)
                {
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}] Expected empty char outside right border");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent foreground  color outside right border");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent background color outside right border");
                }
                else if (y >= bottom)
                {
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}] Expected empty char outside bottom border");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent foreground color outside bottom border");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent background color outside bottom border");
                }
                else
                {
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}]  Expected empty char inside rectangle");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Expected transparent foreground color inside rectangle");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                        $"[{x},{y}] Expected blue background color inside rectangle");
                }
        }

        private static readonly char[] SingleBoxChars =
        {
            '┌', '─', '┐',
            '│', '│',
            '└', '─', '┘'
        };

        private static readonly char[] DoubleBoxChars =
        {
            '╔', '═', '╗',
            '║', '║',
            '╚', '═', '╝'
        };

        private static readonly char[] EdgeBoxChars =
        {
            ' ', '▁', ' ',
            '▕', '▏',
            ' ', '▔', ' '
        };

        private static readonly char[] EdgeWideBoxChars =
        {
            '▗', '▄', '▖',
            '▐', '▌',
            '▝', '▀', '▘'
        };

        private static readonly char[] ThickBoxChars =
        {
            '┏', '━', '┓',
            '┃', '┃',
            '┗', '━', '┛'
        };

        private static readonly char[] BlockBoxChars =
        {
            '█', '█', '█',
            '█', '█',
            '█', '█', '█'
        };

        private static readonly char[] EmptyBoxChars =
        {
            ' ', ' ', ' ',
            ' ', ' ',
            ' ', ' ', ' '
        };

        private enum LinePositions
        {
            UpperLeft = 0,
            Top = 1,
            UpperRight = 2,
            Left = 3,
            Right = 4,
            LowerLeft = 5,
            Bottom = 6,
            LowerRight = 7
        }

        private static readonly object[] BoxVariations =
        {
            new object[] { null, EmptyBoxChars },
            new object[] { CreatePenFactory(Brushes.Red), SingleBoxChars },
            new object[]
                { CreateLinePenFactory(Brushes.Red, LineStyle.SingleLine), SingleBoxChars },
            new object[]
                { CreateLinePenFactory(Brushes.Red, LineStyle.DoubleLine), DoubleBoxChars },
            new object[] { CreateLinePenFactory(Brushes.Red, LineStyle.Edge), EdgeBoxChars },
            new object[]
                { CreateLinePenFactory(Brushes.Red, LineStyle.EdgeWide), EdgeWideBoxChars },
            new object[] { CreateLinePenFactory(Brushes.Red, LineStyle.ThickLine), ThickBoxChars },
            new object[] { CreateLinePenFactory(Brushes.Red, LineStyle.Block), BlockBoxChars },
            new object[] { (Func<IPen>)(() => new Pen(new LineBrush { Brush = Brushes.Red })), SingleBoxChars }
        };

        // NOTE: <Rectangle with stroke in avalonia has interesting semantics
        // <Rectangle with a Pen ends up sending us a rectangle which is 1 smaller on width and height, and .5 as origin so that strokes
        // overlap the edge of the rectangle.
        // We have a bunch of scenarios to test
        // * No pen - just fill the rectangle
        // * Edge chars are drawn outside of the rectangle
        // * Line chars are drawn inside of the rectangle
        // * Rectangle width/height is adjusted by 1 in both dimensions when there is a pen.
        /* Example markup for these test cases.
    <Window.Resources>
        <console:LineBrush x:Key="EdgeBlack" LineStyle="Edge" Brush="Black"/>
        <console:LineBrush x:Key="EdgeWideBlack" LineStyle="EdgeWide" Brush="Black"/>
    </Window.Resources>

    <StackPanel Orientation="Vertical" Spacing="2" Margin="2">
        <!-- just rectangles -->
        <TextBlock>3X3 Rectangle with brush and pen</TextBlock>
        <StackPanel Orientation="Horizontal" Spacing="2">
            <TextBlock>Single</TextBlock>
            <Rectangle Fill="Pink" Width="3" Height="3" Grid.Column="0" Grid.Row="0" StrokeThickness="1" Stroke="Black" />
            <TextBlock>Edge</TextBlock>
            <Rectangle Fill="Pink" Width="3" Height="3" Grid.Column="0" Grid.Row="1" StrokeThickness="1" Stroke="{StaticResource EdgeBlack}"/>
            <TextBlock>EdgeWide</TextBlock>
            <Rectangle Fill="Pink" Width="3" Height="3" Grid.Column="0" Grid.Row="2" StrokeThickness="1" Stroke="{StaticResource EdgeWideBlack}"/>
        </StackPanel>

        <!-- just border wih no background -->
        <TextBlock>Border with pen around 3X3 rectangle with brush</TextBlock>
        <StackPanel Orientation="Horizontal" Spacing="2">
            <TextBlock>Single</TextBlock>
            <Border BorderBrush="Black"
                    BorderThickness="1">
                <Rectangle Fill="Pink" Width="3" Height="3" />
            </Border>

            <TextBlock>Edge</TextBlock>
            <Border BorderThickness="1"
                    BorderBrush="{StaticResource EdgeBlack}" >
                <Rectangle Fill="Pink" Width="3" Height="3" />
            </Border>

            <TextBlock>EdgeWide</TextBlock>
            <Border BorderThickness="1"
                    BorderBrush="{StaticResource EdgeWideBlack}" >
                <Rectangle Fill="Pink" Width="3" Height="3" />
            </Border>
        </StackPanel>

        <!-- border background -->
        <TextBlock>3X3 Border with brush and pen</TextBlock>
        <StackPanel Orientation="Horizontal" Spacing="2">
            <TextBlock>Single</TextBlock>
            <Border BorderBrush="Black"
                    BorderThickness="1"
                    Background="Pink"
                    Width="3" Height="3"/>
            <TextBlock>Edge</TextBlock>
            <Border BorderBrush="{StaticResource EdgeBlack}"
                    BorderThickness="1"
                    Background="Pink"
                    Width="3" Height="3"/>
            <TextBlock>EdgeWide</TextBlock>
            <Border BorderBrush="{StaticResource EdgeWideBlack}"
                    BorderThickness="1"
                    Background="Pink"
                    Width="3" Height="3"/>
        </StackPanel>
    </StackPanel>
        */
        [TestCaseSource(nameof(BoxVariations))]
        public void DrawRectangleWithPen(Func<IPen> createPen, char[] boxChars)
        {
            IPen pen = createPen?.Invoke();
            SetOrigin(_dc, 1, 1);
            // NOTE: Avalonia <Rectangle> ends up sending us a rectangle which is 1 smaller on width and height, this is testing that code path.
            Rect rect = pen != null
                ? new Rect(.5, .5, 1, 1)
                : // pen has smaller rect
                new Rect(.5, .5, 2, 2); // no pen has original rect
            _dc.DrawRectangle(Brushes.Blue, pen, new RoundedRect(rect));
            bool isOuterBox = pen?.Brush is LineBrush lineBrush && lineBrush.HasEdgeLineStyle();

            // move to origin location
            rect = pen != null
                ?
                // pen needs to expand the width and height of where we think the rectangle is
                new Rect(rect.Left + 1, rect.Top + 1, rect.Width + 1, rect.Height + 1)
                :
                // no pen just needs to move to the origin location
                new Rect(rect.Left + 1, rect.Top + 1, rect.Width, rect.Height);

            var newRect = rect.ToPixelRect();
            int bottomRow = newRect.Bottom - 1;
            int rightCol = newRect.Right - 1;
            for (ushort y = 0; y <= newRect.Bottom; y++)
            for (ushort x = 0; x <= newRect.Right; x++)
                if (x < newRect.X || x >= newRect.Right ||
                    y < newRect.Y || y >= newRect.Bottom)
                {
                    // outside of box
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ',
                        $"[{x},{y}] Outside of box expected empty char");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] outside of box expected transparent Foreground");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                        $"[{x},{y}] Outside of box expected transparent background");
                }
                else if (x == newRect.X && y == newRect.Y)
                {
                    // upper left corner
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.UpperLeft],
                        $"[{x},{y}] [{x},{y}] Upper left corner expected {boxChars[(int)LinePositions.UpperLeft]}");
                    if (boxChars[(int)LinePositions.UpperLeft] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Upper left corner expected foreground of red for non empty char");

                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Upper left corner expected blue background");
                }
                else if (x == rightCol && y == newRect.Y)
                {
                    // upper right corner
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.UpperRight],
                        $"[{x},{y}] Upper right corner expected {boxChars[(int)LinePositions.UpperRight]}");
                    if (boxChars[(int)LinePositions.UpperRight] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Upper right corner expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Upper right corner expected foreground of red for non empty char");

                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Upper right corner expected blue background");
                }
                else if (x == rightCol && y == bottomRow)
                {
                    // lower right corner
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.LowerRight],
                        $"[{x},{y}] Lower right corner expected {boxChars[(int)LinePositions.LowerRight]}");
                    if (boxChars[(int)LinePositions.LowerRight] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Lower right corner expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Lower right corner expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Lower right corner expected blue background");
                }
                else if (x == newRect.X && y == bottomRow)
                {
                    // lower left corner
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.LowerLeft],
                        $"[{x},{y}] Lower left corner expected {boxChars[(int)LinePositions.LowerLeft]}");
                    if (boxChars[(int)LinePositions.LowerLeft] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Lower left corner expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Lower left corner expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Lower left corner expected blue background");
                }
                else if (x == newRect.X && y >= newRect.Y && y < newRect.Bottom)
                {
                    // left side
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.Left],
                        $"[{x},{y}] Left side expected {boxChars[(int)LinePositions.Left]}");
                    if (boxChars[(int)LinePositions.Left] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Left side expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Left side expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Left side expected blue background");
                }
                else if (y == newRect.Y && x >= newRect.X && x < rightCol)
                {
                    //top side
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.Top],
                        $"[{x},{y}] Top side expected {boxChars[(int)LinePositions.Top]}");
                    if (boxChars[(int)LinePositions.Top] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Top side expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Top side expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Top side expected blue background");
                }
                else if (x == rightCol && y >= newRect.Y && y < newRect.Bottom)
                {
                    // right side
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.Right],
                        $"[{x},{y}] Right side expected {boxChars[(int)LinePositions.Right]}");
                    if (boxChars[(int)LinePositions.Right] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Right side expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Right side expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Right side expected blue background");
                }
                else if (y == bottomRow && x >= newRect.X && x < newRect.Right)
                {
                    // bottom side
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == boxChars[(int)LinePositions.Bottom],
                        $"[{x},{y}] Bottom side expected {boxChars[(int)LinePositions.Bottom]}");
                    if (boxChars[(int)LinePositions.Bottom] == ' ')
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                            $"[{x},{y}] Bottom side expected transparent for empty char");
                    else
                        Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Red,
                            $"[{x},{y}] Bottom side expected foreground of red for non empty char");
                    if (isOuterBox)
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Transparent,
                            $"[{x},{y}] Upper left corner of outer box expected transparent background");
                    else
                        Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                            $"[{x},{y}] Bottom side expected blue background");
                }
                else if (x > newRect.X && x < rightCol &&
                         y > newRect.Y && y < bottomRow)
                {
                    // inside
                    Assert.IsTrue(_buffer[x, y].Foreground.Symbol.Character == ' ', $"[{x},{y}] Inside expected ' '");
                    Assert.IsTrue(_buffer[x, y].Foreground.Color == Colors.Transparent,
                        $"[{x},{y}] Inside expected transparent for empty char");
                    Assert.IsTrue(_buffer[x, y].Background.Color == Colors.Blue,
                        $"[{x},{y}] Inside expected blue background");
                }
        }

        private static Func<IPen> CreatePenFactory(IBrush brush)
        {
            return () => new Pen(brush);
        }

        private static Func<IPen> CreateLinePenFactory(IBrush brush, LineStyle lineStyle)
        {
            return () => new Pen(new LineBrush { Brush = brush, LineStyle = lineStyle });
        }

        [Test]
        public void FillRectangleWithHorizontalGradientMapsToShapeBounds()
        {
            // No clip pushed: the clip is the whole buffer, yet the gradient must still sweep across the
            // rectangle's own 4-cell width (it is mapped onto the shape, not the clip).
            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(255, 255, 255), 0),
                    new GradientStop(Color.FromRgb(255, 0, 0), 1)
                }
            };
            _dc.DrawRectangle(brush, null, new Rect(0, 0, 4, 1));

            Assert.AreEqual(Color.FromArgb(255, 255, 223, 223), _buffer[0, 0].Background.Color);
            Assert.AreEqual(Color.FromArgb(255, 255, 159, 159), _buffer[1, 0].Background.Color);
            Assert.AreEqual(Color.FromArgb(255, 255, 96, 96), _buffer[2, 0].Background.Color);
            Assert.AreEqual(Color.FromArgb(255, 255, 32, 32), _buffer[3, 0].Background.Color);
        }

        [Test]
        public void DrawRectangleBorderGradientSpansWholeRectangle()
        {
            // No clip pushed: a gradient border must still sweep across the rectangle's own width, so the
            // four edges share one gradient mapped onto the rectangle bounds (not each edge's 1-cell extent).
            var pen = new Pen(new LineBrush
            {
                Brush = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Color.FromRgb(255, 255, 255), 0),
                        new GradientStop(Color.FromRgb(255, 0, 0), 1)
                    }
                },
                LineStyle = LineStyle.SingleLine
            });
            _dc.DrawRectangle(null, pen, new Rect(0, 0, 6, 3));

            // A width-6 rect draws its right/bottom edges at x=6/y=3. Gradient bounds = the rect (width 6),
            // so t=(x+0.5)/6 across the top edge: '┌' at x=0 is light, '┐' at x=6 clamps to red.
            Assert.IsTrue(_buffer[0, 0].Foreground.Symbol.Character == '┌');
            Assert.IsTrue(_buffer[6, 0].Foreground.Symbol.Character == '┐');
            Assert.AreEqual(Color.FromArgb(255, 255, 234, 234), _buffer[0, 0].Foreground.Color);
            Assert.AreEqual(Color.FromArgb(255, 255, 0, 0), _buffer[6, 0].Foreground.Color);
            Assert.AreNotEqual(_buffer[0, 0].Foreground.Color, _buffer[6, 0].Foreground.Color);

            // bottom edge shares the same horizontal gradient => same colors at the same X.
            Assert.IsTrue(_buffer[0, 3].Foreground.Symbol.Character == '└');
            Assert.AreEqual(_buffer[0, 0].Foreground.Color, _buffer[0, 3].Foreground.Color);
            Assert.AreEqual(_buffer[6, 0].Foreground.Color, _buffer[6, 3].Foreground.Color);
        }

        [Test]
        public void DrawRectangleBorderWithLineBrushWithoutLineStyleUsesSingleLine()
        {
            var pen = new Pen(new LineBrush { Brush = Brushes.Red });

            Assert.DoesNotThrow(() => _dc.DrawRectangle(null, pen, new Rect(0, 0, 6, 3)));
            Assert.AreEqual('┌', _buffer[0, 0].Foreground.Symbol.Character);
            Assert.AreEqual('┐', _buffer[6, 0].Foreground.Symbol.Character);
            Assert.AreEqual('└', _buffer[0, 3].Foreground.Symbol.Character);
            Assert.AreEqual('┘', _buffer[6, 3].Foreground.Symbol.Character);
        }

        [Test]
        public void DrawLineWithEmptyLineBrushDrawsNothing()
        {
            // A LineBrush loses its inner brush when, for example, its DynamicResource is released while
            // a frame is still rendering. There is nothing to draw, so the line is skipped silently
            // instead of raising ExtractColorFromPenNotSupported.
            Pixel before = _buffer[1, 0];
            var pen = new Pen(new LineBrush { LineStyle = LineStyle.SingleLine });

            Assert.DoesNotThrow(() => _dc.DrawLine(pen, new Point(0, 0), new Point(4, 0)));
            Assert.AreEqual(before, _buffer[1, 0]);
        }

        [Test]
        public void DrawLineWithUnsupportedInnerBrushUsesTheDefaultAnswer()
        {
            // An image brush cannot color line cells. The default answer to ExtractColorFromPenNotSupported
            // must have the type both callers expect, (IBrush, LineStyles), so the line is drawn in black.
            var pen = new Pen(new LineBrush { Brush = new ImageBrush(), LineStyle = LineStyle.SingleLine });

            Assert.DoesNotThrow(() => _dc.DrawLine(pen, new Point(0, 0), new Point(4, 0)));
            Assert.AreEqual(Colors.Black, _buffer[1, 0].Foreground.Color);
        }

        [Test]
        public void DrawLineWithGradientBrushSamplesPerCell()
        {
            _dc.PushClip(new Rect(0, 0, 6, 1));
            var brush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(255, 255, 255), 0),
                    new GradientStop(Color.FromRgb(255, 0, 0), 1)
                }
            };
            _dc.DrawLine(new Pen(brush), new Point(0, 0), new Point(6, 0));

            // line chars are drawn with a per-cell sampled foreground color
            Assert.IsTrue(_buffer[0, 0].Foreground.Symbol.Character == '─');
            Assert.AreEqual(Color.FromArgb(255, 255, 234, 234), _buffer[0, 0].Foreground.Color);
            Assert.AreEqual(Color.FromArgb(255, 255, 21, 21), _buffer[5, 0].Foreground.Color);
            Assert.AreNotEqual(_buffer[0, 0].Foreground.Color, _buffer[5, 0].Foreground.Color);
        }

        /// <summary>Draws <paramref name="text" /> from glyphs looked up in the character map, skipping the shaper.</summary>
        private static void DrawFromCharacterMap(DrawingContextImpl dc, ushort x, ushort y, string text, IBrush brush)
        {
            SetOrigin(dc, x, y);
            var platformRender = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>();
            if (!FontManager.Current.TryGetGlyphTypeface(Typeface.Default, out GlyphTypeface typeface))
                throw new InvalidOperationException("Could not get GlyphTypeface");

            GlyphInfo[] glyphs = text.Select((c, i) =>
            {
                Assert.IsTrue(typeface.CharacterToGlyphMap.TryGetGlyph(c, out ushort glyph), $"'{c}' not in the map");
                return new GlyphInfo(glyph, i, c.ToString().MeasureText());
            }).ToArray();

            IGlyphRunImpl glyphRunImpl = platformRender.CreateGlyphRun(typeface, 1, glyphs, default);
            dc.DrawGlyphRun(brush, glyphRunImpl);
        }

        internal static void DrawText(DrawingContextImpl dc, ushort x, ushort y, string text, IBrush brush)
        {
            SetOrigin(dc, x, y);
            var platformRender = AvaloniaLocator.Current.GetService<IPlatformRenderInterface>();
            var textShaper = AvaloniaLocator.Current.GetService<ITextShaperImpl>();
            if (!FontManager.Current.TryGetGlyphTypeface(Typeface.Default, out GlyphTypeface typeface))
                throw new InvalidOperationException("Could not get GlyphTypeface");

            ShapedBuffer glyphs =
                textShaper.ShapeText(text.AsMemory(), new TextShaperOptions(typeface, typeface.Metrics.DesignEmHeight));
            //var shapedText = new GlyphRun(typeface,
            //    1,
            //    text.AsMemory(),
            //    glyphs,
            //    default(Point),
            //    0);
            IGlyphRunImpl glyphRunImpl = platformRender.CreateGlyphRun(typeface, glyphs.FontRenderingEmSize,
                glyphs.ToList(), default);
            dc.DrawGlyphRun(brush, glyphRunImpl);
        }

        private static readonly object[] OverlapBoxVariations =
        {
            new object[]
            {
                new Rect(-.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.SingleLine),
                """
                ─┐                                                                              
                 │                                                                              
                ─┘
                """
            },

            new object[]
            {
                new Rect(0.5, 0.5, 1, 1),
                CreateLinePenFactory(Brushes.Black, LineStyle.SingleLine),
                """
                ┌┐                                                                              
                └┘
                """
            },
            new object[]
            {
                new Rect(-1.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.SingleLine),
                """
                ┐                                                                               
                │                                                                               
                ┘
                """
            },
            new object[]
            {
                new Rect(-.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.DoubleLine),
                """
                ═╗                                                                              
                 ║                                                                              
                ═╝
                """
            },
            new object[]
            {
                new Rect(-.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.Edge),
                """
                ▁                                                                               
                 ▏                                                                              
                ▔                              
                """
            },
            new object[]
            {
                new Rect(-1.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.Edge),
                """

                ▏                                                                               

                """
            },
            new object[]
            {
                new Rect(-.5, 0, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.EdgeWide),
                """
                ▄▖                                                                              
                 ▌                                                                              
                ▀▘                                                                              
                """
            },
            new object[]
            {
                new Rect(0, -.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.SingleLine),
                """
                │ │                                                                             
                └─┘                                                                             
                """
            },
            new object[]
            {
                new Rect(0, -1.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.SingleLine),
                """
                └─┘                                                                             
                """
            },
            new object[]
            {
                new Rect(0, -.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.DoubleLine),
                """
                ║ ║                                                                             
                ╚═╝                                                                             
                """
            },
            new object[]
            {
                new Rect(0, -.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.Edge),
                """
                ▕ ▏                                                                             
                 ▔                                                                              
                """
            },
            new object[]
            {
                new Rect(0, -1.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.Edge),
                """
                 ▔                                                                              
                """
            },
            new object[]
            {
                new Rect(0, -.5, 2, 2),
                CreateLinePenFactory(Brushes.Black, LineStyle.EdgeWide),
                """
                ▐ ▌                                                                             
                ▝▀▘                                                                             
                """
            }
        };


        [TestCaseSource(nameof(OverlapBoxVariations))]
        public void DrawBoxOverEdge(Rect rect, Func<IPen> createPen, string expected)
        {
            IPen pen = createPen();
            _dc.DrawRectangle(null, pen, rect);

            string text = _buffer.PrintBuffer();
            Assert.AreEqual(expected.Trim(), text.Trim());
        }

        private static readonly object[] LineVariations =
        {
            new object[]
            {
                new Point(0.5, 0.5),
                new Point(1.5, 0.5),
                """
                ──                                                                              
                """
            },
            new object[]
            {
                new Point(-0.5, 0.5),
                new Point(0.5, 0.5),
                """
                ─                
                """
            },
            new object[]
            {
                new Point(0.5, 0.5),
                new Point(0.5, 1.5),
                """
                │                                                                               
                │  
                """
            },
            new object[]
            {
                new Point(0.5, -0.5),
                new Point(0.5, 0.5),
                """
                │                                                                               
                """
            }
        };

        [TestCase(LineStyle.SingleLine, '─', '│')]
        [TestCase(LineStyle.DoubleLine, '═', '║')]
        [TestCase(LineStyle.ThickLine, '━', '┃')]
        [TestCase(LineStyle.Block, '█', '█')]
        [TestCase(LineStyle.SingleLineDashed, '╶', '╎')]
        [TestCase(LineStyle.SingleLineDotted, '╌', '┊')]
        [TestCase(LineStyle.ThickLineDashed, '╺', '╏')]
        [TestCase(LineStyle.ThickLineDotted, '╍', '┋')]
        [TestCase(LineStyle.Edge, '─', '│')]
        [TestCase(LineStyle.EdgeWide, '─', '│')]
        public void DrawLineUsesLineStyle(LineStyle lineStyle, char horizontal, char vertical)
        {
            var pen = new Pen(new LineBrush { Brush = Brushes.Red, LineStyle = lineStyle });
            _dc.DrawLine(pen, new Point(1, 0), new Point(4, 0));
            _dc.DrawLine(pen, new Point(0, 1), new Point(0, 4));

            Assert.AreEqual(horizontal, _buffer[2, 0].Foreground.Symbol.Character);
            Assert.AreEqual(vertical, _buffer[0, 2].Foreground.Symbol.Character);
        }

        [TestCase(4, 0, 5, 1)]
        [TestCase(0, 4, 1, 5)]
        public void LineRenderBoundsCoverItsCells(int endX, int endY, int width, int height)
        {
            var line = Line.CreateMyLine(new Point(0, 0), new Point(endX, endY));

            // Avalonia does not draw geometry with empty render bounds
            Assert.AreEqual(new Rect(0, 0, width, height), line.GetRenderBounds(null));
            Assert.AreEqual(new Rect(0, 0, endX, endY), line.Bounds);
        }

        [TestCaseSource(nameof(LineVariations))]
        public void DrawLines(Point start, Point end, string expected)
        {
            _dc.DrawLine(new Pen(Brushes.Black), start, end);
            string text = _buffer.PrintBuffer();
            Assert.AreEqual(expected.Trim(), text.Trim());
        }

        [Test]
        public void DrawRoundedRectangle()
        {
            DrawRounded(Brushes.Blue, new Pen(Brushes.Red), new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows("╭──╮", "│  │", "╰──╯");
            Assert.AreEqual(Colors.Red, _buffer[0, 0].Foreground.Color);
            Assert.AreEqual(Colors.Blue, _buffer[0, 0].Background.Color);
        }

        [Test]
        public void DrawRoundedRectangleTwiceStaysRounded()
        {
            for (int i = 0; i < 2; i++)
                DrawRounded(null, new Pen(Brushes.Red), new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows("╭──╮", "│  │", "╰──╯");
        }

        [Test]
        public void DrawRectangleWithIndividuallyRoundedCorners()
        {
            DrawRounded(null, new Pen(Brushes.Red), new Rect(0.5, 0.5, 3, 2), new CornerRadius(1, 0, 1, 0));

            AssertRows("╭──┐", "│  │", "└──╯");
        }

        [TestCase(LineStyle.DoubleLine, "╔══╗")]
        [TestCase(LineStyle.EdgeWide, "▗▄▄▖")]
        public void DrawRoundedRectangleWithOtherLineStylesIsSquare(LineStyle lineStyle, string firstRow)
        {
            var pen = new Pen(new LineBrush { Brush = Brushes.Red, LineStyle = lineStyle });
            DrawRounded(null, pen, new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows(firstRow);
        }

        [TestCase(LineStyle.ThickLine, "╭━━╮", "┃  ┃", "╰━━╯")]
        [TestCase(LineStyle.Block, "▟██▙", "█  █", "▜██▛")]
        [TestCase(LineStyle.SingleLineDashed, "╭╶╶╮", "╎  ╎", "╰╶╶╯")]
        [TestCase(LineStyle.SingleLineDotted, "╭╌╌╮", "┊  ┊", "╰╌╌╯")]
        [TestCase(LineStyle.ThickLineDashed, "╭╺╺╮", "╏  ╏", "╰╺╺╯")]
        [TestCase(LineStyle.ThickLineDotted, "╭╍╍╮", "┋  ┋", "╰╍╍╯")]
        public void DrawRoundedRectangleWithLineStyle(LineStyle lineStyle, params string[] rows)
        {
            DrawRounded(null, CreatePen(lineStyle), new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows(rows);
        }

        [TestCase(LineStyle.SingleLineDashed, "┌╶╶┐", "╎  ╎", "└╶╶┘")]
        [TestCase(LineStyle.ThickLineDotted, "┏╍╍┓", "┋  ┋", "┗╍╍┛")]
        public void DashedRectangleHasSolidCorners(LineStyle lineStyle, params string[] rows)
        {
            DrawRounded(null, CreatePen(lineStyle), new Rect(0.5, 0.5, 3, 2), default);

            AssertRows(rows);
        }

        [Test]
        public void DrawRoundedRectangleWithDifferentStylesPerSide()
        {
            var lineStyles = new LineStyles(LineStyle.ThickLine, LineStyle.SingleLine, LineStyle.Block, LineStyle.DoubleLine);
            var pen = new Pen(new LineBrush { Brush = Brushes.Red, LineStyle = lineStyles });
            DrawRounded(null, pen, new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows("╭──█", "┃  █", "┗══█");
        }

        [TestCase(LineStyle.ThickLine, "╭━━┱─")]
        [TestCase(LineStyle.Block, "▟███─")]
        [TestCase(LineStyle.SingleLineDashed, "╭╶╶┬─")]
        public void LineThroughRoundedCornerKeepsItsStyle(LineStyle lineStyle, string firstRow)
        {
            DrawRounded(null, CreatePen(lineStyle), new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));
            _dc.DrawLine(new Pen(Brushes.Red), new Point(3.5, 0.5), new Point(4.5, 0.5));

            AssertRows(firstRow);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ThickHeaderJoinsSingleLineRows(bool thickFirst)
        {
            if (thickFirst) DrawHeader();
            DrawRounded(null, new Pen(Brushes.Red), new Rect(0.5, 2.5, 3, 2), default);
            if (!thickFirst) DrawHeader();

            AssertRows("┏━━┓", "┃  ┃", "┡━━┩", "│  │", "└──┘");
            return;

            void DrawHeader()
            {
                DrawRounded(null, CreatePen(LineStyle.ThickLine), new Rect(0.5, 0.5, 3, 2), default);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LineThroughRoundedCornerMakesItSquare(bool lineFirst)
        {
            var pen = new Pen(Brushes.Red);
            if (lineFirst) DrawCrossingLines();
            DrawRounded(null, pen, new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));
            if (!lineFirst) DrawCrossingLines();

            // top right is continued to the right, bottom left is continued down
            AssertRows("╭──┬─", "│  │", "├──╯", "│");
            return;

            void DrawCrossingLines()
            {
                _dc.DrawLine(pen, new Point(3.5, 0.5), new Point(4.5, 0.5));
                _dc.DrawLine(pen, new Point(0.5, 2.5), new Point(0.5, 3.5));
            }
        }

        [Test]
        public void AdjacentRoundedRectanglesShareSquareJunctions()
        {
            var pen = new Pen(Brushes.Red);
            DrawRounded(null, pen, new Rect(0.5, 0.5, 3, 2), new CornerRadius(1));
            DrawRounded(null, pen, new Rect(3.5, 0.5, 3, 2), new CornerRadius(1));

            AssertRows("╭──┬──╮", "│  │  │", "╰──┴──╯");
        }

        [TestCase(true, false, 4, 1, "│")]
        [TestCase(false, true, 4, 2, "", "────")]
        [TestCase(false, true, 1, 1, "─")]
        public void DrawBorderWithOneSide(bool left, bool bottom, int width, int height, params string[] rows)
        {
            var geometry = StreamGeometryImpl.CreateBorder(new Rect(0, 0, width, height),
                new BorderSides(left, false, false, bottom), default);
            _dc.DrawGeometry(Brushes.Red, null, geometry);

            AssertRows(rows);
        }

        [TestCase(true, true, false, false, 2, 1, "┌─")]
        [TestCase(false, false, true, true, 2, 1, "─┘")]
        [TestCase(true, true, false, false, 1, 1, "┌")]
        [TestCase(true, true, false, false, 1, 2, "┌", "│")]
        [TestCase(true, true, false, true, 3, 1, "├──")]
        public void DrawBorderWithCornersInOneRowOrColumn(bool left, bool top, bool right, bool bottom, int width,
            int height, params string[] rows)
        {
            var geometry = StreamGeometryImpl.CreateBorder(new Rect(0, 0, width, height),
                new BorderSides(left, top, right, bottom), default);
            _dc.DrawGeometry(Brushes.Red, null, geometry);

            AssertRows(rows);
        }

        [TestCase(true, true, false, false, 1, 1, "▗")]
        [TestCase(false, false, true, true, 1, 1, "▘")]
        [TestCase(true, true, false, false, 2, 1, "▗▄")]
        [TestCase(true, true, false, false, 1, 2, "▗", "▐")]
        public void DrawWideEdgeBorderWithCornersInOneRowOrColumn(bool left, bool top, bool right, bool bottom,
            int width, int height, params string[] rows)
        {
            var geometry = StreamGeometryImpl.CreateBorder(new Rect(0, 0, width, height),
                new BorderSides(left, top, right, bottom), default);
            var brush = new LineBrush { Brush = Brushes.Red, LineStyle = LineStyle.EdgeWide };
            _dc.DrawGeometry(brush, null, geometry);

            AssertRows(rows);
        }

        [Test]
        public void FillDoesNotCoverTheGapBetweenFigures()
        {
            var geometry = new StreamGeometryImpl();
            using (IStreamGeometryContextImpl context = geometry.Open())
            {
                context.BeginFigure(new Point(0, 0));
                context.LineTo(new Point(2, 0));
                context.LineTo(new Point(2, 2));
                context.LineTo(new Point(0, 2));
                context.LineTo(new Point(0, 0));
                context.EndFigure(true);

                context.BeginFigure(new Point(8, 8));
                context.ArcTo(new Point(10, 8), new Size(1, 1), 0, false, SweepDirection.Clockwise);
                context.ArcTo(new Point(8, 8), new Size(1, 1), 0, false, SweepDirection.Clockwise);
                context.EndFigure(true);
            }

            _dc.DrawGeometry(Brushes.Blue, null, geometry);

            Assert.AreEqual(Colors.Blue, _buffer[1, 1].Background.Color);
            Assert.AreEqual(Colors.Transparent, _buffer[5, 5].Background.Color);
        }

        // the radius is not limited to the size of the rectangle
        [TestCase(1, 1, "╭──╮", "│  │", "╰──╯")]
        [TestCase(2, 2, "╭──╮", "│  │", "╰──╯")]
        [TestCase(10, 10, "╭──╮", "│  │", "╰──╯")]
        [TestCase(1, 0, "┌──┐", "│  │", "└──┘")]
        public void DrawRectangleShapeWithRadius(double radiusX, double radiusY, params string[] rows)
        {
            StreamGeometryImpl geometry = CreateRoundedRectangle(new Rect(0.5, 0.5, 3, 2), radiusX, radiusY);
            _dc.DrawGeometry(Brushes.Blue, new Pen(Brushes.Red), geometry);

            AssertRows(rows);
            Assert.AreEqual(Colors.Blue, _buffer[0, 0].Background.Color);
            Assert.AreEqual(Colors.Blue, _buffer[3, 2].Background.Color);
            Assert.AreEqual(Colors.Transparent, _buffer[4, 2].Background.Color);
        }

        [Test]
        public void DrawUnfilledRoundedFigure()
        {
            StreamGeometryImpl geometry = CreateRoundedRectangle(new Rect(0.5, 0.5, 3, 2), 1, 1, false);
            _dc.DrawGeometry(Brushes.Blue, new Pen(Brushes.Red), geometry);

            AssertRows("╭──╮", "│  │", "╰──╯");
            Assert.AreEqual(Colors.Transparent, _buffer[0, 0].Background.Color);
            Assert.AreEqual(Colors.Transparent, _buffer[1, 1].Background.Color);
        }

        [Test]
        public void DrawRoundedFigureThatReturnsToItsStartWithoutClosing()
        {
            StreamGeometryImpl geometry = CreateRoundedRectangle(new Rect(0.5, 0.5, 3, 2), 1, 1, isClosed: false);
            _dc.DrawGeometry(null, new Pen(Brushes.Red), geometry);

            AssertRows("╭──╮", "│  │", "╰──╯");
        }

        [Test]
        public void OpenFigureDoesNotGetItsMissingCorner()
        {
            var geometry = new StreamGeometryImpl();
            using (IStreamGeometryContextImpl context = geometry.Open())
            {
                context.BeginFigure(new Point(1, 0));
                context.LineTo(new Point(4, 0));
                context.ArcTo(new Point(5, 1), new Size(1, 1), 0, false, SweepDirection.Clockwise);
                context.LineTo(new Point(5, 5));
                context.LineTo(new Point(0, 5));
                context.LineTo(new Point(0, 1));
                context.EndFigure(false);
            }

            _dc.DrawGeometry(null, new Pen(Brushes.Red), geometry);

            AssertRows(" ────", "│    │");
        }

        [Test]
        public void ArcAlongASideIsNotARoundedCorner()
        {
            var geometry = new StreamGeometryImpl();
            using (IStreamGeometryContextImpl context = geometry.Open())
            {
                context.BeginFigure(new Point(0, 0), false);
                context.LineTo(new Point(6, 0));
                context.LineTo(new Point(6, 4));
                context.ArcTo(new Point(3, 4), new Size(1.5, 1.5), 0, false, SweepDirection.Clockwise);
                context.LineTo(new Point(0, 4));
                context.LineTo(new Point(0, 0));
                context.EndFigure(true);
            }

            Assert.IsNull(geometry.RoundedRectangle);

            _dc.DrawGeometry(null, new Pen(Brushes.Red), geometry);

            Assert.AreEqual('─', _buffer[2, 4].Foreground.Symbol.Character);
            Assert.AreEqual(' ', _buffer[4, 4].Foreground.Symbol.Character);
        }

        [Test]
        public void RoundedFigureWithTransparentFillDrawsOnlyItsOutline()
        {
            StreamGeometryImpl geometry = CreateRoundedRectangle(new Rect(0.5, 0.5, 3, 2), 1, 1);
            _dc.DrawGeometry(new SolidColorBrush(Colors.Blue, 0), new Pen(Brushes.Red), geometry);

            AssertRows("╭──╮", "│  │", "╰──╯");
            Assert.AreEqual(Colors.Transparent, _buffer[0, 0].Background.Color);
            Assert.AreEqual(Colors.Transparent, _buffer[1, 1].Background.Color);
        }

        [Test]
        public void RoundedFigureWithTransparentPenDrawsOnlyItsFill()
        {
            StreamGeometryImpl geometry = CreateRoundedRectangle(new Rect(0.5, 0.5, 3, 2), 1, 1);
            _dc.DrawGeometry(Brushes.Blue, new Pen(new SolidColorBrush(Colors.Red, 0)), geometry);

            AssertRows("", "", "");
            Assert.AreEqual(Colors.Blue, _buffer[0, 0].Background.Color);
            Assert.AreEqual(Colors.Blue, _buffer[3, 2].Background.Color);
            Assert.AreEqual(Colors.Transparent, _buffer[4, 2].Background.Color);
        }

        // the same calls as Avalonia's GeometryBuilder.DrawRoundedCornersRectangle
        private static StreamGeometryImpl CreateRoundedRectangle(Rect rect, double radiusX, double radiusY,
            bool isFilled = true, bool isClosed = true)
        {
            var geometry = new StreamGeometryImpl();
            using IStreamGeometryContextImpl context = geometry.Open();
            context.BeginFigure(new Point(rect.Left + radiusX, rect.Top), isFilled);
            context.LineTo(new Point(rect.Right - radiusX, rect.Top));
            ArcTo(rect.Right, rect.Top + radiusY);
            context.LineTo(new Point(rect.Right, rect.Bottom - radiusY));
            ArcTo(rect.Right - radiusX, rect.Bottom);
            context.LineTo(new Point(rect.Left + radiusX, rect.Bottom));
            ArcTo(rect.Left, rect.Bottom - radiusY);
            context.LineTo(new Point(rect.Left, rect.Top + radiusY));
            ArcTo(rect.Left + radiusX, rect.Top);
            context.EndFigure(isClosed);
            return geometry;

            void ArcTo(double x, double y)
            {
                context.ArcTo(new Point(x, y), new Size(radiusX, radiusY), 0, false, SweepDirection.Clockwise);
            }
        }

        private static Pen CreatePen(LineStyle lineStyle)
        {
            return new Pen(new LineBrush { Brush = Brushes.Red, LineStyle = lineStyle });
        }

        private void DrawRounded(IBrush brush, IPen pen, Rect rect, CornerRadius radius)
        {
            _dc.DrawRectangle(brush, pen, new RoundedRect(rect, radius));
        }

        private void AssertRows(params string[] rows)
        {
            string[] actual = _buffer.PrintBuffer().Split('\n').Take(rows.Length).Select(row => row.TrimEnd())
                .ToArray();
            CollectionAssert.AreEqual(rows, actual);
        }

        internal static PixelBufferCoordinate SetOrigin(DrawingContextImpl dc, ushort x, ushort y)
        {
            dc.Transform = new Matrix(1, 0, 0, 1, x, y);
            return new PixelBufferCoordinate(x, y);
        }

        public void Dispose()
        {
            _consoleTopLevelImpl?.Dispose();
        }
    }
}