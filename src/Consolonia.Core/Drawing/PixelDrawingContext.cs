using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Consolonia.Controls.Brushes;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.Text;
using Consolonia.Core.Text.Fonts;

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
        Vector cellPixels) : IDrawingContextImplWithEffects
    {
        private readonly Matrix _toPixels = Matrix.CreateScale(cellPixels);
        private readonly Matrix _toCells = Matrix.CreateScale(1 / cellPixels.X, 1 / cellPixels.Y);
        private Matrix _transform = Matrix.Identity;

        /// <summary>The cell at the top left of the bitmap. Set before <see cref="Transform" />.</summary>
        public PixelPoint Origin { get; set; }

        public Matrix Transform
        {
            get => _transform;
            set
            {
                _transform = value;
                inner.Transform = _toCells * value * Matrix.CreateTranslation(-Origin.X, -Origin.Y) * _toPixels;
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
            inner.DrawGeometry(ToPixels(brush), ToPixels(pen), ToPixels(geometry));
        }

        public void DrawRectangle(IBrush brush, IPen pen, RoundedRect rect, BoxShadows boxShadows = default)
        {
            inner.DrawRectangle(ToPixels(brush), ToPixels(pen), ToPixels(rect), ToPixels(boxShadows));
        }

        public void DrawEllipse(IBrush brush, IPen pen, Rect rect)
        {
            inner.DrawEllipse(ToPixels(brush), ToPixels(pen), ToPixels(rect));
        }

        public void DrawGlyphRun(IBrush foreground, IGlyphRunImpl glyphRun)
        {
            PixelFont font = (AvaloniaLocator.Current.GetService<IPlatformRenderInterface>() as
                ConsoloniaRenderInterface)?.PixelFont;
            if (font != null && glyphRun is GlyphRunImpl { ConsoleTypeface: ConsoleTypeface typeface } run)
            {
                font.Draw(inner, ToPixels(foreground), run, typeface, cellPixels);
                return;
            }

            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawGlyphRunNotSupported, this, foreground,
                glyphRun);
        }

        public void DrawRegion(IBrush brush, IPen pen, IPlatformRenderInterfaceRegion region)
        {
            using IPlatformRenderInterfaceRegion pixels = ToPixels(region);
            inner.DrawRegion(ToPixels(brush), ToPixels(pen), pixels);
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
            PushOpacityMask(opacityMask, opacityMaskRect);
            DrawBitmap(source, 1, new Rect(source.PixelSize.ToSize(1)), destRect);
            PopOpacityMask();
        }

        public IDrawingContextLayerImpl CreateLayer(PixelSize size)
        {
            return new PixelLayer(renderInterface, size, new PixelSize((int)cellPixels.X, (int)cellPixels.Y),
                new Vector(1, 1));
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
            using IPlatformRenderInterfaceRegion pixels = ToPixels(region);
            inner.PushClip(pixels);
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
            inner.PushOpacityMask(ToPixels(mask), ToPixels(bounds));
        }

        public void PopOpacityMask()
        {
            inner.PopOpacityMask();
        }

        public void PushGeometryClip(IGeometryImpl clip)
        {
            inner.PushGeometryClip(ToPixels(clip));
        }

        public void PopGeometryClip()
        {
            inner.PopGeometryClip();
        }

        public void PushEffect(Rect? clipRect, IEffect effect)
        {
            if (inner is IDrawingContextImplWithEffects effects)
                effects.PushEffect(clipRect is { } rect ? ToPixels(rect) : null, ToPixels(effect));
        }

        public void PopEffect()
        {
            if (inner is IDrawingContextImplWithEffects effects)
                effects.PopEffect();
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

        private IBrush ToPixels(IBrush brush)
        {
            if (brush is LineBrush lineBrush)
                brush = lineBrush.Snapshot.Brush;

            return brush switch
            {
                ILinearGradientBrush linear when IsAbsolute(linear.StartPoint) || IsAbsolute(linear.EndPoint) =>
                    new ImmutableLinearGradientBrush(ToImmutable(linear.GradientStops), linear.Opacity,
                        ToImmutable(linear.Transform), ToPixels(linear.TransformOrigin), linear.SpreadMethod,
                        ToPixels(linear.StartPoint), ToPixels(linear.EndPoint)),
                IRadialGradientBrush radial when IsAbsolute(radial.Center) || IsAbsolute(radial.GradientOrigin) ||
                                                 radial.RadiusX.Unit == RelativeUnit.Absolute ||
                                                 radial.RadiusY.Unit == RelativeUnit.Absolute =>
                    new ImmutableRadialGradientBrush(ToImmutable(radial.GradientStops), radial.Opacity,
                        ToImmutable(radial.Transform), ToPixels(radial.TransformOrigin), radial.SpreadMethod,
                        ToPixels(radial.Center), ToPixels(radial.GradientOrigin),
                        ToPixels(radial.RadiusX, cellPixels.X), ToPixels(radial.RadiusY, cellPixels.Y)),
                IConicGradientBrush conic when IsAbsolute(conic.Center) =>
                    new ImmutableConicGradientBrush(ToImmutable(conic.GradientStops), conic.Opacity,
                        ToImmutable(conic.Transform), ToPixels(conic.TransformOrigin), conic.SpreadMethod,
                        ToPixels(conic.Center), conic.Angle),
                _ => brush
            };
        }

        private static bool IsAbsolute(RelativePoint point)
        {
            return point.Unit == RelativeUnit.Absolute;
        }

        private static ImmutableGradientStop[] ToImmutable(IReadOnlyList<IGradientStop> stops)
        {
            return stops.Select(stop => new ImmutableGradientStop(stop.Offset, stop.Color)).ToArray();
        }

        private static ImmutableTransform ToImmutable(ITransform transform)
        {
            return transform == null ? null : new ImmutableTransform(transform.Value);
        }

        private RelativePoint ToPixels(RelativePoint point)
        {
            return IsAbsolute(point) ? new RelativePoint(point.Point * _toPixels, RelativeUnit.Absolute) : point;
        }

        private static RelativeScalar ToPixels(RelativeScalar scalar, double pixels)
        {
            return scalar.Unit == RelativeUnit.Absolute
                ? new RelativeScalar(scalar.Scalar * pixels, RelativeUnit.Absolute)
                : scalar;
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

        private IGeometryImpl ToPixels(IGeometryImpl geometry)
        {
            return PixelGeometry.ToFallback(geometry, renderInterface).WithTransform(_toPixels);
        }

        private IPlatformRenderInterfaceRegion ToPixels(IPlatformRenderInterfaceRegion region)
        {
            IPlatformRenderInterfaceRegion pixels = renderInterface.CreateRegion();
            foreach (LtrbPixelRect rect in region.Rects)
                pixels.AddRect(new LtrbPixelRect
                {
                    Left = (int)(rect.Left * cellPixels.X),
                    Top = (int)(rect.Top * cellPixels.Y),
                    Right = (int)(rect.Right * cellPixels.X),
                    Bottom = (int)(rect.Bottom * cellPixels.Y)
                });
            return pixels;
        }

        private IEffect ToPixels(IEffect effect)
        {
            return effect switch
            {
                IBlurEffect blur => new ImmutableBlurEffect(blur.Radius * cellPixels.X),
                IDropShadowEffect shadow => new ImmutableDropShadowEffect(shadow.OffsetX * cellPixels.X,
                    shadow.OffsetY * cellPixels.Y, shadow.BlurRadius * cellPixels.X, shadow.Color, shadow.Opacity),
                _ => effect
            };
        }

        private BoxShadows ToPixels(BoxShadows shadows)
        {
            if (shadows.Count == 0)
                return shadows;

            var rest = new BoxShadow[shadows.Count - 1];
            for (int i = 0; i < rest.Length; i++)
                rest[i] = ToPixels(shadows[i + 1]);
            return new BoxShadows(ToPixels(shadows[0]), rest);
        }

        private BoxShadow ToPixels(BoxShadow shadow)
        {
            return shadow with
            {
                OffsetX = shadow.OffsetX * cellPixels.X,
                OffsetY = shadow.OffsetY * cellPixels.Y,
                Blur = shadow.Blur * cellPixels.X,
                Spread = shadow.Spread * cellPixels.X
            };
        }

        private PixelPen ToPixels(IPen pen)
        {
            return pen == null ? null : new PixelPen(pen, ToPixels(pen.Brush), pen.Thickness * cellPixels.X);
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
