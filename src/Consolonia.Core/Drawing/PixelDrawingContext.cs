using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Controls.Brushes;
using Consolonia.Core.Infrastructure;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     Draws in cell coordinates into a bitmap of real pixels with the fallback renderer.
    /// </summary>
    /// <remarks>
    ///     Cells are not square. Scaling through the transform would make a stroke thicker in one direction,
    ///     so the shapes are scaled and their strokes are not. A stroke thickness of 1 is the width of a cell.
    /// </remarks>
    internal sealed class PixelDrawingContext(
        IDrawingContextImpl inner,
        IPlatformRenderInterface renderInterface,
        Vector cellPixels) : IDrawingContextImpl
    {
        private readonly Matrix _toPixels = Matrix.CreateScale(cellPixels);
        private readonly Matrix _toCells = Matrix.CreateScale(1 / cellPixels.X, 1 / cellPixels.Y);
        private Matrix _transform = Matrix.Identity;

        public Matrix Transform
        {
            get => _transform;
            set
            {
                _transform = value;
                inner.Transform = _toCells * value * _toPixels;
            }
        }

        public void Dispose()
        {
            inner.Dispose();
        }

        public void Clear(Color color)
        {
            inner.Clear(color);
        }

        public void DrawLine(IPen pen, Point p1, Point p2)
        {
            inner.DrawLine(ToPixels(pen), p1 * _toPixels, p2 * _toPixels);
        }

        public void DrawGeometry(IBrush brush, IPen pen, IGeometryImpl geometry)
        {
            IGeometryImpl pixelGeometry = geometry switch
            {
                PixelGeometry pixels => pixels.Inner,
                StreamGeometryImpl { Pixels: { } pixels } => pixels,
                Line line => renderInterface.CreateLineGeometry(line.From, line.To),
                Rectangle rectangle => renderInterface.CreateRectangleGeometry(rectangle.Rect),
                _ => null
            };

            if (pixelGeometry == null)
            {
                ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawGeometryNotSupported, this, brush,
                    pen, geometry);
                return;
            }

            inner.DrawGeometry(Unwrap(brush), ToPixels(pen), pixelGeometry.WithTransform(_toPixels));
        }

        public void DrawRectangle(IBrush brush, IPen pen, RoundedRect rect, BoxShadows boxShadows = default)
        {
            inner.DrawRectangle(Unwrap(brush), ToPixels(pen), ToPixels(rect), boxShadows);
        }

        public void DrawEllipse(IBrush brush, IPen pen, Rect rect)
        {
            inner.DrawEllipse(Unwrap(brush), ToPixels(pen), ToPixels(rect));
        }

        public void DrawGlyphRun(IBrush foreground, IGlyphRunImpl glyphRun)
        {
            // The fallback renderer cannot draw console glyphs.
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawGlyphRunNotSupported, this, foreground,
                glyphRun);
        }

        public void DrawRegion(IBrush brush, IPen pen, IPlatformRenderInterfaceRegion region)
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawRegionNotSupported, this, brush, pen,
                region);
        }

        public void DrawBitmap(IBitmapImpl source, double opacity, Rect sourceRect, Rect destRect)
        {
            IBitmapImpl bitmap = source switch
            {
                AspectRatioAdjustedBitmap adjusted => adjusted.InnerBitmap,
                PixelLayer layer => layer.Bitmap,
                _ => source
            };
            Matrix toBitmap = Matrix.CreateScale((double)bitmap.PixelSize.Width / source.PixelSize.Width,
                (double)bitmap.PixelSize.Height / source.PixelSize.Height);
            inner.DrawBitmap(bitmap, opacity, sourceRect.TransformToAABB(toBitmap), ToPixels(destRect));
        }

        public void DrawBitmap(IBitmapImpl source, IBrush opacityMask, Rect opacityMaskRect, Rect destRect)
        {
            throw new NotImplementedException();
        }

        public IDrawingContextLayerImpl CreateLayer(PixelSize size)
        {
            throw new NotSupportedException();
        }

        public void PushClip(Rect clip)
        {
            inner.PushClip(ToPixels(clip));
        }

        public void PushClip(RoundedRect clip)
        {
            inner.PushClip(ToPixels(clip));
        }

        public void PushClip(IPlatformRenderInterfaceRegion region)
        {
            throw new NotSupportedException();
        }

        public void PopClip()
        {
            inner.PopClip();
        }

        public void PushLayer(Rect bounds)
        {
            inner.PushLayer(ToPixels(bounds));
        }

        public void PopLayer()
        {
            inner.PopLayer();
        }

        public void PushOpacity(double opacity, Rect? bounds)
        {
            inner.PushOpacity(opacity, bounds is { } rect ? ToPixels(rect) : null);
        }

        public void PopOpacity()
        {
            inner.PopOpacity();
        }

        public void PushOpacityMask(IBrush mask, Rect bounds)
        {
            inner.PushOpacityMask(mask, ToPixels(bounds));
        }

        public void PopOpacityMask()
        {
            inner.PopOpacityMask();
        }

        public void PushGeometryClip(IGeometryImpl clip)
        {
            throw new NotSupportedException();
        }

        public void PopGeometryClip()
        {
            throw new NotSupportedException();
        }

        public void PushRenderOptions(RenderOptions renderOptions)
        {
            inner.PushRenderOptions(renderOptions);
        }

        public void PopRenderOptions()
        {
            inner.PopRenderOptions();
        }

        public void PushTextOptions(TextOptions textOptions)
        {
            inner.PushTextOptions(textOptions);
        }

        public void PopTextOptions()
        {
            inner.PopTextOptions();
        }

        public object GetFeature(Type t)
        {
            return null;
        }

        private static IBrush Unwrap(IBrush brush)
        {
            return brush is LineBrush lineBrush ? lineBrush.Snapshot.Brush : brush;
        }

        private Rect ToPixels(Rect rect)
        {
            return rect.TransformToAABB(_toPixels);
        }

        private RoundedRect ToPixels(RoundedRect rect)
        {
            return new RoundedRect(ToPixels(rect.Rect), ToPixels(rect.RadiiTopLeft), ToPixels(rect.RadiiTopRight),
                ToPixels(rect.RadiiBottomRight), ToPixels(rect.RadiiBottomLeft));
        }

        private Vector ToPixels(Vector radii)
        {
            return new Vector(radii.X * cellPixels.X, radii.Y * cellPixels.Y);
        }

        private PixelPen ToPixels(IPen pen)
        {
            return pen == null ? null : new PixelPen(pen, Unwrap(pen.Brush), pen.Thickness * cellPixels.X);
        }

        private sealed class PixelPen(IPen pen, IBrush brush, double thickness) : IPen
        {
            public IBrush Brush => brush;
            public IDashStyle DashStyle => pen.DashStyle;
            public PenLineCap LineCap => pen.LineCap;
            public PenLineJoin LineJoin => pen.LineJoin;
            public double MiterLimit => pen.MiterLimit;
            public double Thickness => thickness;
        }
    }
}
