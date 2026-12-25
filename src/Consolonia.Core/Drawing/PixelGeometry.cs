using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     A geometry of the fallback renderer. It has no equivalent in characters, so it is only drawn inside
    ///     a <see cref="PixelLayer" />.
    /// </summary>
    internal class PixelGeometry(IGeometryImpl inner) : IGeometryImpl
    {
        public IGeometryImpl Inner { get; } = inner;

        /// <summary>
        ///     Returns <paramref name="geometry" /> as a geometry of the fallback renderer, or null if it has none.
        /// </summary>
        public static IGeometryImpl ToFallback(IGeometryImpl geometry, IPlatformRenderInterface fallback)
        {
            return geometry switch
            {
                PixelGeometry pixels => pixels.Inner,
                StreamGeometryImpl stream => stream.Pixels,
                Line line => fallback.CreateLineGeometry(line.From, line.To),
                Rectangle rectangle => fallback.CreateRectangleGeometry(rectangle.Rect),
                _ => null
            };
        }

        public Rect Bounds => Inner.Bounds;

        public double ContourLength => Inner.ContourLength;

        public Rect GetRenderBounds(IPen pen)
        {
            return Inner.GetRenderBounds(pen);
        }

        public IGeometryImpl GetWidenedGeometry(IPen pen)
        {
            return new PixelGeometry(Inner.GetWidenedGeometry(pen));
        }

        public bool FillContains(Point point)
        {
            return Inner.FillContains(point);
        }

        public bool StrokeContains(IPen pen, Point point)
        {
            return Inner.StrokeContains(pen, point);
        }

        public IGeometryImpl Intersect(IGeometryImpl geometry)
        {
            throw new NotImplementedException();
        }

        public ITransformedGeometryImpl WithTransform(Matrix transform)
        {
            return new TransformedPixelGeometry(Inner.WithTransform(transform), this, transform);
        }

        public bool TryGetPointAtDistance(double distance, out Point point)
        {
            return Inner.TryGetPointAtDistance(distance, out point);
        }

        public bool TryGetPointAndTangentAtDistance(double distance, out Point point, out Point tangent)
        {
            return Inner.TryGetPointAndTangentAtDistance(distance, out point, out tangent);
        }

        public bool TryGetSegment(double startDistance, double stopDistance, bool startOnBeginFigure,
            out IGeometryImpl segmentGeometry)
        {
            if (!Inner.TryGetSegment(startDistance, stopDistance, startOnBeginFigure, out segmentGeometry))
                return false;

            segmentGeometry = new PixelGeometry(segmentGeometry);
            return true;
        }
    }

    internal sealed class TransformedPixelGeometry(IGeometryImpl inner, IGeometryImpl source, Matrix transform)
        : PixelGeometry(inner), ITransformedGeometryImpl
    {
        public IGeometryImpl SourceGeometry { get; } = source;

        public Matrix Transform { get; } = transform;
    }
}
