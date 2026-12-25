//DUPFINDER_ignore
//todo: this file is under refactoring. Restore the duplication finder

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;
using Consolonia.Core.Text;
using Consolonia.Core.Text.Fonts;

namespace Consolonia.Core.Drawing
{
    internal partial class DrawingContextImpl : IDrawingContextImpl
    {
        private readonly Stack<PixelRect> _clipStack = new(100);
        private readonly PixelBuffer _pixelBuffer;
        private readonly Matrix _postTransform = Matrix.Identity;

        // ReSharper disable once CollectionNeverQueried.Local
        private readonly Stack<RenderOptions> _renderOptions = new();
        private readonly RenderTarget _renderTarget;
        private Matrix _transform = Matrix.Identity;

        // A second underline over these cells before the next glyph run is a double underline.
        // The cell's own decoration can't tell: glyphs blended over it keep the previous frame's underline.
        private PixelRect _underlinedSinceGlyphRun;

        public DrawingContextImpl(ConsoleWindowImpl consoleWindowImpl, RenderTarget renderTarget)
        {
            ConsoleWindowImpl = consoleWindowImpl;
            _renderTarget = renderTarget;
            _pixelBuffer = consoleWindowImpl.PixelBuffer;
            _clipStack.Push(_pixelBuffer.Size);
        }

        // ReSharper disable once ConvertToAutoPropertyWhenPossible Don't use this inside the class
        internal PixelBuffer PixelBuffer => _pixelBuffer;

        internal ConsoleWindowImpl ConsoleWindowImpl { get; }

        private PixelRect CurrentClip => _clipStack.Peek();

        void IDisposable.Dispose()
        {
            _renderTarget.EndDrawing();
        }

        public void Clear(Color color)
        {
            // todo: try to throw an exception here, there will be an exception in logger
            /*if (color != Colors.Transparent)
            {
                ConsoloniaPlatform.RaiseNotSupported(1);
                return;
            }

            _pixelBuffer.Foreach((_, _, _) =>
                new Pixel(PixelBackground.Default));*/
        }

        public void DrawEllipse(IBrush brush, IPen pen, Rect rect)
        {
            if (CanDrawAsPixels(brush) && CanDrawAsPixels(pen?.Brush) &&
                TryDrawAsPixels(rect.Inflate(pen?.Thickness ?? 0), context => context.DrawEllipse(brush, pen, rect)))
                return;

            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawEllipseNotSupported);
        }

        public void DrawGlyphRun(IBrush foreground, IGlyphRunImpl glyphRun)
        {
            _underlinedSinceGlyphRun = default;

            if (glyphRun.FontRenderingEmSize.IsNearlyEqual(0)) return;

            if (glyphRun is not GlyphRunImpl glyphRunImpl)
            {
                glyphRunImpl = ConsoloniaPlatform.RaiseNotSupported<GlyphRunImpl>(
                    NotSupportedRequestCode.DrawGlyphRunNotSupported, this, foreground, glyphRun);
                if (glyphRunImpl == null)
                    return;
            }

            if (TryDrawGlyphRunAsPixels(foreground, glyphRunImpl)) return;

            if (foreground is not ISolidColorBrush solidColorBrush)
            {
                solidColorBrush = ConsoloniaPlatform.RaiseNotSupported<ISolidColorBrush>(
                    NotSupportedRequestCode.DrawStringWithNonSolidColorBrush, this, foreground);

                if (solidColorBrush == null)
                    return;
            }

            IGlyphRunRender glyphTypefaceRender = glyphRunImpl.ConsoleTypeface;

            Color foregroundColor = solidColorBrush.Color;
            var startPosition = new Point().Transform(Transform).ToPixelPoint();
            glyphTypefaceRender.DrawGlyphRun(this, startPosition, glyphRunImpl, foregroundColor,
                out PixelRect rectToRefresh);

            ConsoleWindowImpl.DirtyRegions.AddRect(rectToRefresh);
        }

        public IDrawingContextLayerImpl CreateLayer(PixelSize size)
        {
            throw new NotSupportedException(); // todo: check if we have any benefits with layers
        }

        public void PushClip(Rect clip)
        {
            Rect localClip = clip;
            PushPixelClip(!HasPixelTransform ? null : context => context.PushClip(localClip));
            PushCellClip(clip);
        }

        private void PushCellClip(Rect clip)
        {
            // Pixels can cover part of a cell, so a clip that they follow takes every cell it touches.
            PixelRect cells = _pixelClips.Peek() != null || HasPixelTransform
                ? CoveredCells(clip)
                : new Rect(clip.Position.Transform(Transform), clip.BottomRight.Transform(Transform)).ToPixelRect();
            _clipStack.Push(CurrentClip.Intersect(cells));
        }

        public void PushClip(RoundedRect clip)
        {
            if (clip.IsRounded)
                ConsoloniaPlatform.RaiseNotSupported(
                    NotSupportedRequestCode.PushClipWithRoundedRectNotSupported, this, clip);

            PushClip(clip.Rect);
        }

        public void PushClip(IPlatformRenderInterfaceRegion region)
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.PushClipRegionNotSupported);

            // we need to keep clipstack aligned even if this is an approximation.
            PushClip(new Rect(region.Bounds.Left,
                region.Bounds.Top,
                region.Bounds.Right - region.Bounds.Left,
                region.Bounds.Bottom - region.Bounds.Top));
        }

        public void PopClip()
        {
            _clipStack.Pop();
            _pixelClips.Pop();
        }

        public void PushOpacity(double opacity, Rect? bounds)
        {
            if (opacity.IsNearlyEqual(1)) return;
            ConsoloniaPlatform.RaiseNotSupported(
                NotSupportedRequestCode.PushOpacityNotSupported, this, opacity, bounds);
        }

        public void PopOpacity()
        {
            ConsoloniaPlatform.RaiseNotSupported(
                NotSupportedRequestCode.PushOpacityNotSupported, this);
        }

        public void PushOpacityMask(IBrush mask, Rect bounds)
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.PushOpacityNotSupported);
        }

        public void PopOpacityMask()
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.PushOpacityNotSupported);
        }

        public void PushGeometryClip(IGeometryImpl clip)
        {
            // Cells follow the bounds, pixels the shape.
            bool isShape = clip is PixelGeometry or StreamGeometryImpl { IsBox: false, Pixels: not null };
            PushPixelClip(isShape || HasPixelTransform ? context => context.PushGeometryClip(clip) : null);
            PushCellClip(clip.Bounds);
        }

        public void PopGeometryClip()
        {
            PopClip();
        }

        public void PushRenderOptions(RenderOptions renderOptions)
        {
            _renderOptions.Push(renderOptions);
        }

        public void PopRenderOptions()
        {
            _renderOptions.Pop();
        }

        public void PushTextOptions(TextOptions textOptions)
        {
            // Avalonia pushes text options around each text draw. Text is already shaped into glyph runs here.
        }

        public void PopTextOptions()
        {
        }

        public object GetFeature(Type t)
        {
            // No optional features -- in particular no Skia lease. Null is how a drawing context says so:
            // ImmediateDrawingContext.TryGetFeature passes this straight back, and callers such as a custom
            // draw operation asking for ISkiaSharpApiLeaseFeature fall back when it is null. Throwing took
            // down the render loop instead.
            return null;
        }

        public Matrix Transform
        {
            get => _transform;
            set => _transform = value * _postTransform;
        }

        public void DrawRegion(IBrush brush, IPen pen, IPlatformRenderInterfaceRegion region)
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawRegionNotSupported);
        }

        public void PushLayer(Rect bounds)
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.PushLayerNotSupported);
        }

        public void PopLayer()
        {
            ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.PushLayerNotSupported);
        }


        public void DrawPixel(Pixel pixel, PixelPoint position)
        {
            if (position.Y < CurrentClip.Y || position.Y >= CurrentClip.Bottom) return;

            if (CurrentClip.ContainsExclusive(position))
                _pixelBuffer.Blend(position, in pixel);

            if (pixel.Width == 1)
                return;

            int rightLimit = int.Min(CurrentClip.Right, position.X + pixel.Width) - 1;

            int leftLimit = int.Max(CurrentClip.X, position.X + 1);

            var tail = new Pixel(PixelForeground.Empty, pixel.Background);
            for (int x = leftLimit; x <= rightLimit; x++)
            {
                PixelPoint positionInSequence = position.WithX(x);
                Pixel blendedPixel = _pixelBuffer[positionInSequence].Blend(in tail);

                _pixelBuffer[positionInSequence] = new Pixel(PixelForeground.Empty, blendedPixel.Background);
            }
        }
    }
}