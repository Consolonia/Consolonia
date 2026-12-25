using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Consolonia.Controls;
using Consolonia.Controls.Brushes;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;
using Consolonia.Core.Text;
using Consolonia.Core.Text.Fonts;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     Draws what characters cannot show as pixels: the cells are copied to a bitmap, the fallback renderer
    ///     draws over them, and the cells that changed are put back.
    /// </summary>
    internal partial class DrawingContextImpl
    {
        // One entry per clip, null for a clip that whole cells can follow.
        private readonly Stack<Action<PixelDrawingContext>> _pixelClips = new();

        private ConsoloniaRenderInterface _consoloniaRenderInterface;

        private ConsoloniaRenderInterface ConsoloniaRenderInterface => _consoloniaRenderInterface ??=
            AvaloniaLocator.Current.GetService<IPlatformRenderInterface>() as ConsoloniaRenderInterface;

        private bool SupportsPixelImages =>
            ConsoleWindowImpl.Console.Capabilities.HasFlag(ConsoleCapabilities.SupportsPixelImages);

        /// <summary>The transform or the clip cannot be followed by characters.</summary>
        private bool NeedsPixels => HasPixelTransform || _pixelClips.Any(clip => clip != null);

        private bool HasPixelTransform => ConsoloniaRenderInterface?.Fallback != null && !IsMove(Transform) && Math.Abs(Transform.GetDeterminant()) > 1e-6;

        private static bool IsMove(Matrix matrix)
        {
            const double tolerance = 1e-6;
            return Math.Abs(matrix.M11 - 1) < tolerance && Math.Abs(matrix.M22 - 1) < tolerance &&
                   Math.Abs(matrix.M12) < tolerance && Math.Abs(matrix.M21) < tolerance &&
                   Math.Abs(matrix.M13) < tolerance && Math.Abs(matrix.M23) < tolerance;
        }

        private static bool CanDrawAsPixels(IBrush brush)
        {
            return brush switch
            {
                null or ISolidColorBrush or IGradientBrush => true,
                LineBrush line => CanDrawAsPixels(line.Snapshot.Brush),
                _ => false
            };
        }

        private bool TryDrawGeometryAsPixels(IBrush brush, IPen pen, IGeometryImpl geometry)
        {
            bool needsPixels = geometry is PixelGeometry or StreamGeometryImpl { UsesPixelBounds: true }
                or Line { IsDiagonal: true };
            if ((!needsPixels && !NeedsPixels) || !CanDrawAsPixels(brush) || !CanDrawAsPixels(pen?.Brush) ||
                PixelGeometry.ToFallback(geometry, ConsoloniaRenderInterface?.Fallback) == null)
                return false;

            return TryDrawAsPixels(geometry.GetRenderBounds(pen), context => context.DrawGeometry(brush, pen, geometry));
        }

        private bool TryDrawLineAsPixels(IPen pen, Point p1, Point p2)
        {
            bool isDecoration = pen.Thickness is UnderlineThickness or StrikethroughThickness;
            bool isDiagonal = !p1.X.IsNearlyEqual(p2.X) && !p1.Y.IsNearlyEqual(p2.Y);
            if ((!isDiagonal && !NeedsPixels) || !CanDrawAsPixels(pen.Brush))
                return false;

            if (isDecoration)
            {
                if (!SupportsPixelImages)
                    return !Transform.NoRotation();

                var offset = new Vector(0, pen.Thickness.IsNearlyEqual(UnderlineThickness) ? 0.93 : 0.55);
                pen = new Avalonia.Media.Immutable.ImmutablePen(pen.Brush?.ToImmutable(), 0.12);
                (p1, p2) = (p1 + offset, p2 + offset);
            }

            return TryDrawAsPixels(new Rect(p1, p2).Normalize().Inflate(pen.Thickness),
                context => context.DrawLine(pen, p1, p2));
        }

        private bool TryDrawRectangleAsPixels(IBrush brush, IPen pen, RoundedRect rect, BoxShadows boxShadows)
        {
            if (!NeedsPixels || !CanDrawAsPixels(brush) || !CanDrawAsPixels(pen?.Brush))
                return false;

            return TryDrawAsPixels(boxShadows.TransformBounds(rect.Rect).Inflate(pen?.Thickness ?? 0),
                context => context.DrawRectangle(brush, pen, rect, boxShadows));
        }

        private bool TryDrawGlyphRunAsPixels(IBrush foreground, GlyphRunImpl glyphRun)
        {
            // Letters of 2x2 blocks cannot be read, so without an image protocol the text stays text.
            if (!NeedsPixels || !SupportsPixelImages || glyphRun.ConsoleTypeface is not ConsoleTypeface ||
                ConsoloniaRenderInterface.PixelFont == null)
                return false;

            return glyphRun.GlyphInfos.Count == 0 ||
                   TryDrawAsPixels(glyphRun.Bounds.Inflate(new Thickness(0, 0, 1, 0)),
                       context => context.DrawGlyphRun(foreground, glyphRun));
        }

        private bool TryDrawBitmapAsPixels(IBitmapImpl source, double opacity, Rect sourceRect, Rect destRect)
        {
            // A bitmap that is only scaled has a cached conversion.
            bool isScaled = Transform is { M11: > 0, M22: > 0 } && Transform.NoRotation();
            if (source is not PixelLayer && (!NeedsPixels || (isScaled && _pixelClips.All(clip => clip == null))))
                return false;

            var options = new RenderOptions { BitmapInterpolationMode = GetBitmapInterpolationMode() };
            return TryDrawAsPixels(destRect, context =>
            {
                context.PushRenderOptions(options);
                context.DrawBitmap(source, opacity, sourceRect, destRect);
                context.PopRenderOptions();
            });
        }

        private bool TryDrawAsPixels(Rect bounds, Action<PixelDrawingContext> draw)
        {
            IPlatformRenderInterface fallback = ConsoloniaRenderInterface?.Fallback;
            if (fallback == null)
                return false;

            PixelRect cells = CurrentClip.Intersect(CoveredCells(bounds));
            if (cells.Width <= 0 || cells.Height <= 0)
                return true;

            IConsoleOutput console = ConsoleWindowImpl.Console;
            var cell = new PixelSize(console.CellPixelWidth, console.CellPixelHeight);
            var size = new PixelSize(cells.Width * cell.Width, cells.Height * cell.Height);
            byte[] before = GC.AllocateUninitializedArray<byte>(size.Width * size.Height * 4);
            for (int y = 0; y < cells.Height; y++)
            for (int x = 0; x < cells.Width; x++)
                CellPixels.Read(_pixelBuffer[new PixelPoint(cells.X + x, cells.Y + y)], before, size.Width, x, y, cell);

            byte[] after = GC.AllocateUninitializedArray<byte>(before.Length);
            using (var layer = new PixelLayer(fallback, cells.Size, cell, new Vector(1, 1)))
            {
                layer.Fill(before);
                using (var context = (PixelDrawingContext)layer.CreateDrawingContext())
                {
                    context.Origin = cells.Position;
                    foreach (Action<PixelDrawingContext> clip in _pixelClips.Reverse())
                        clip?.Invoke(context);
                    context.Transform = Transform;
                    draw(context);
                }

                BitmapConverter.GetVisiblePixels(layer, fallback, size, new PixelRect(size),
                    BitmapInterpolationMode.None, after);
            }

            bool images = SupportsPixelImages;
            bool complexEmoji = console.Capabilities.HasFlag(ConsoleCapabilities.SupportsComplexEmoji);
            for (int y = 0; y < cells.Height; y++)
            {
                bool keepsText = false;
                for (int x = 0; x < cells.Width; x++)
                {
                    var position = new PixelPoint(cells.X + x, cells.Y + y);
                    Pixel below = _pixelBuffer[position];
                    double changed = CellPixels.GetChangedShare(before, after, size.Width, x, y, cell);
                    // The second half of a wide character goes the way of the first.
                    keepsText = below.Foreground.Symbol.IsEmpty ? keepsText : CellPixels.HasText(below) && changed < 0.5;
                    if (changed == 0)
                        continue;

                    if (images)
                        _pixelBuffer[position] = new Pixel(
                            keepsText ? below.Foreground : PixelImageBitmapConverter.PictureCellForeground,
                            new PixelBackground(Colors.Transparent,
                                CellPixels.ToImage(after, size.Width, x, y, cell)), below.CaretStyle);
                    else if (!keepsText)
                        _pixelBuffer[position] = CellPixels.ToBlock(after, size.Width, x, y, cell, complexEmoji);
                }
            }

            ConsoleWindowImpl.DirtyRegions.AddRect(cells);
            return true;
        }

        /// <summary>Every cell that the transformed rectangle touches.</summary>
        private PixelRect CoveredCells(Rect rect)
        {
            const double tolerance = 1e-6;
            rect = rect.TransformToAABB(Transform);
            return new PixelRect(
                new PixelPoint((int)Math.Floor(rect.X + tolerance), (int)Math.Floor(rect.Y + tolerance)),
                new PixelPoint((int)Math.Ceiling(rect.Right - tolerance), (int)Math.Ceiling(rect.Bottom - tolerance)));
        }

        private void PushPixelClip(Action<PixelDrawingContext> push)
        {
            Matrix transform = Transform;
            _pixelClips.Push(push == null
                ? null
                : context =>
                {
                    context.Transform = transform;
                    push(context);
                });
        }
    }
}
