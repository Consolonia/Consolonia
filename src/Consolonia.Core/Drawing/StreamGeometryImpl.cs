using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;

namespace Consolonia.Core.Drawing
{
    internal class StreamGeometryImpl : IStreamGeometryImpl
    {
        private readonly List<Rectangle> _fills = [];
        private readonly List<Line> _strokes = [];

        public IReadOnlyList<Line> Strokes => _strokes;

        /// <summary>
        ///     Set when this geometry is a single rectangle with arcs at its corners.
        /// </summary>
        public RoundedRect? RoundedRectangle { get; private set; }

        /// <summary>
        ///     Set when this geometry is a border frame, which is painted with the fill brush.
        /// </summary>
        public BorderShape? Border { get; private init; }

        public IReadOnlyList<Rectangle> Fills => _fills;
        // private SKPath _path;

        private Rect _bounds;

        public StreamGeometryImpl(IGeometryImpl pixels = null)
        {
            Pixels = pixels;
        }

        /// <summary>The same path in the fallback renderer, for drawing in a <see cref="PixelLayer" />.</summary>
        public IGeometryImpl Pixels { get; }

        /// <summary>The path has curves, which cannot be drawn with characters.</summary>
        public bool HasCurves { get; private set; }

        private bool HasDiagonals { get; set; }

        private bool HasArcs { get; set; }

        /// <summary>A border could be made of the path: four straight sides, maybe with rounded corners.</summary>
        public bool IsBox => !HasCurves && !HasDiagonals && _strokes.Count == 4;

        public bool UsesPixelBounds => Pixels != null && Border == null && RoundedRectangle == null &&
                                       (HasCurves || HasDiagonals || HasArcs);

        public Rect Bounds
        {
            get => UsesPixelBounds ? Pixels.Bounds : _bounds;
            private set => _bounds = value;
        }

        public double ContourLength => _strokes.Sum(l => l.ContourLength);

        public IStreamGeometryImpl Clone()
        {
            var cloneGeometry = new StreamGeometryImpl((Pixels as IStreamGeometryImpl)?.Clone() ?? Pixels)
            {
                HasCurves = HasCurves, HasDiagonals = HasDiagonals, HasArcs = HasArcs,
                Border = Border, RoundedRectangle = RoundedRectangle
            };
            foreach (Line cloneLine in _strokes.Select(l => new Line(l.PStart, l.PEnd, this, l.Transform)))
                cloneGeometry._strokes.Add(cloneLine);
            foreach (Rectangle cloneRect in _fills.Select(r => new Rectangle(r.Rect, r, r.Transform)))
                cloneGeometry._fills.Add(cloneRect);
            cloneGeometry.Bounds = _bounds;
            return cloneGeometry;
        }

        public bool FillContains(Point point)
        {
            if (UsesPixelBounds)
                return Pixels.FillContains(point);

            return _fills.Any(rect => rect.FillContains(point));
        }

        public Rect GetRenderBounds(IPen pen)
        {
            if (UsesPixelBounds)
                return Pixels.GetRenderBounds(pen);

            if (Border != null)
                return Bounds;

            if (RoundedRectangle != null)
                return Bounds.Inflate((pen?.Thickness ?? 0) / 2);

            Rect strokeBounds = _strokes.Aggregate(new Rect(), (rect, line) => rect.Union(line.GetRenderBounds(pen)));
            return _fills.Aggregate(strokeBounds, (rect, r) => rect.Union(r.GetRenderBounds(pen)));
        }

        public IGeometryImpl GetWidenedGeometry(IPen pen)
        {
            return Pixels != null
                ? new PixelGeometry(Pixels.GetWidenedGeometry(pen))
                : throw new NotImplementedException();
        }

        public IGeometryImpl Intersect(IGeometryImpl geometry)
        {
            return geometry.Intersect(this);
        }

        public IStreamGeometryContextImpl Open()
        {
            return new StreamGeometryContextImpl(this);
        }

        public bool StrokeContains(IPen pen, Point point)
        {
            if (UsesPixelBounds)
                return Pixels.StrokeContains(pen, point);

            return _strokes.Any(line => line.StrokeContains(pen, point));
        }

        public bool TryGetPointAndTangentAtDistance(double distance, out Point point, out Point tangent)
        {
            return Pixels?.TryGetPointAndTangentAtDistance(distance, out point, out tangent) ??
                   throw new NotImplementedException();
        }

        public bool TryGetPointAtDistance(double distance, out Point point)
        {
            return Pixels?.TryGetPointAtDistance(distance, out point) ?? throw new NotImplementedException();
        }

        public bool TryGetSegment(double startDistance, double stopDistance, bool startOnBeginFigure,
            [NotNullWhen(true)] out IGeometryImpl segmentGeometry)
        {
            if (Pixels == null)
                throw new NotImplementedException();

            if (!Pixels.TryGetSegment(startDistance, stopDistance, startOnBeginFigure, out segmentGeometry))
                return false;

            segmentGeometry = new PixelGeometry(segmentGeometry);
            return true;
        }

        public ITransformedGeometryImpl WithTransform(Matrix transform)
        {
            return Pixels != null
                ? new TransformedPixelGeometry(Pixels.WithTransform(transform), this, transform)
                : throw new NotImplementedException();
        }


        public static StreamGeometryImpl CreateBorder(Rect bounds, BorderSides sides, RoundedCorners corners,
            IGeometryImpl pixels = null)
        {
            var rect = new Rect(bounds.X, bounds.Y, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));
            return new StreamGeometryImpl(pixels) { Bounds = bounds, Border = new BorderShape(rect, sides, corners) };
        }

        /// <summary>
        ///     A Consolonia implementation of a <see cref="IStreamGeometryContextImpl" />.
        /// </summary>
        private class StreamGeometryContextImpl : IStreamGeometryContextImpl
        {
            private readonly StreamGeometryImpl _geometryImpl;
            private readonly IStreamGeometryContextImpl _pixels;
            private readonly List<(Point From, Point To)> _lines = [];
            private int _arcCount;
            private int _figureCount;
            private bool _hasSideArc;
            private bool _isFilled;
            private Point _lastPoint;
            private Point _startPoint;

            /// <summary>
            ///     Initializes a new instance of the StreamGeometryContextImpl class.
            ///     <param name="geometryImpl">Geometry to operate on.</param>
            /// </summary>
            public StreamGeometryContextImpl(StreamGeometryImpl geometryImpl)
            {
                _geometryImpl = geometryImpl;
                _pixels = (geometryImpl.Pixels as IStreamGeometryImpl)?.Open();
            }

            /// <inheritdoc />
            public void LineTo(Point point, bool isStroked)
            {
                _pixels?.LineTo(point, isStroked);
                LineTo(point);
            }

            /// <inheritdoc />
            public void ArcTo(Point point, Size size, double rotationAngle, bool isLargeArc,
                SweepDirection sweepDirection, bool isStroked)
            {
                _geometryImpl.HasArcs = true;
                _pixels?.ArcTo(point, size, rotationAngle, isLargeArc, sweepDirection, isStroked);
                _arcCount++;
                // a corner arc moves along both axes; one that stays on a side bulges out of it unless it is flat
                if (size is { Width: > 0, Height: > 0 } &&
                    point.X.IsNearlyEqual(_lastPoint.X) != point.Y.IsNearlyEqual(_lastPoint.Y))
                    _hasSideArc = true;
                _lastPoint = point;
            }

            /// <inheritdoc />
            public void CubicBezierTo(Point point1, Point point2, Point point3, bool isStroked)
            {
                _geometryImpl.HasCurves = true;
                _lastPoint = point3;
                if (_pixels != null)
                    _pixels.CubicBezierTo(point1, point2, point3, isStroked);
                else
                    ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.CubicBezierToNotSupported);
            }

            /// <inheritdoc />
            public void QuadraticBezierTo(Point point1, Point point2, bool isStroked)
            {
                _geometryImpl.HasCurves = true;
                _lastPoint = point2;
                if (_pixels != null)
                    _pixels.QuadraticBezierTo(point1, point2, isStroked);
                else
                    ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.QuadraticBezierToNotSupported);
            }

            /// <inheritdoc />
            public void BeginFigure(Point startPoint, bool isFilled)
            {
                _pixels?.BeginFigure(startPoint, isFilled);
                _figureCount++;
                _isFilled = isFilled;
                _lastPoint = startPoint;
                _startPoint = startPoint;
            }

            public void EndFigure(bool isClosed)
            {
                _pixels?.EndFigure(isClosed);
                RoundedRect? roundedRectangle = GetRoundedRectangle(isClosed);
                _geometryImpl.RoundedRectangle = roundedRectangle;
                Rect bound = roundedRectangle?.Rect ??
                             _geometryImpl._strokes.Aggregate(new Rect(), (rect, line) => rect.Union(line.Bounds));
                _geometryImpl.Bounds = bound;
                if (_isFilled)
                {
                    // Process vertical and horizontal strokes to determine fill rectangles
                    List<Rect> fillRectangles = roundedRectangle != null && !bound.IsEmpty()
                        ? [bound]
                        : ProcessRectilinearStrokesToFillRectangles(_geometryImpl._strokes, bound);
                    foreach (Rect rect in fillRectangles) _geometryImpl._fills.Add(new Rectangle(rect, _geometryImpl));
                }
            }

            /// <inheritdoc />
            public void SetFillRule(FillRule fillRule)
            {
                _pixels?.SetFillRule(fillRule);
            }

            public void Dispose()
            {
                _pixels?.Dispose();
            }

            /// <summary>
            ///     Recognizes the path Avalonia builds for a rounded rectangle: top, right, bottom and left, joined by arcs.
            /// </summary>
            private RoundedRect? GetRoundedRectangle(bool isClosed)
            {
                if (_figureCount != 1 || _lines.Count != 4 || _arcCount is 0 or > 4 || _hasSideArc)
                    return null;

                bool endsAtStart = _lastPoint.X.IsNearlyEqual(_startPoint.X) &&
                                   _lastPoint.Y.IsNearlyEqual(_startPoint.Y);
                if (!isClosed && !endsAtStart)
                    return null;

                (Point From, Point To) top = _lines[0], right = _lines[1], bottom = _lines[2], left = _lines[3];
                if (!top.From.Y.IsNearlyEqual(top.To.Y) || !bottom.From.Y.IsNearlyEqual(bottom.To.Y) ||
                    !right.From.X.IsNearlyEqual(right.To.X) || !left.From.X.IsNearlyEqual(left.To.X))
                    return null;

                // Avalonia does not limit the radius, so only the position of each side is reliable, not its ends
                var topLeft = new Point(left.From.X, top.From.Y);
                var bottomRight = new Point(right.From.X, bottom.From.Y);
                if (bottomRight.X < topLeft.X || bottomRight.Y < topLeft.Y)
                    return null;

                return new RoundedRect(new Rect(topLeft, bottomRight),
                    new Vector(top.From.X - topLeft.X, left.To.Y - topLeft.Y),
                    new Vector(bottomRight.X - top.To.X, right.From.Y - topLeft.Y),
                    new Vector(bottomRight.X - bottom.From.X, bottomRight.Y - right.To.Y),
                    new Vector(bottom.To.X - topLeft.X, bottomRight.Y - left.From.Y));
            }

            public void LineTo(Point point)
            {
                if (!_lastPoint.X.IsNearlyEqual(point.X) && !_lastPoint.Y.IsNearlyEqual(point.Y))
                    _geometryImpl.HasDiagonals = true;

                _lines.Add((_lastPoint, point));
                // our strokes are oriented from UpperLeft corner to Right or Down
                if (_lastPoint.X > point.X || _lastPoint.Y > point.Y)
                    _geometryImpl._strokes.Add(new Line(point, _lastPoint));
                else
                    _geometryImpl._strokes.Add(new Line(_lastPoint, point));
                _lastPoint = point;
            }

            /// <summary>
            ///     Processes rectilinear (only horizontal and vertical) strokes to determine fill rectangles
            /// </summary>
            /// <param name="strokes">Collection of horizontal and vertical strokes</param>
            /// <param name="bounds">Bounding rectangle of all strokes</param>
            /// <returns>Collection of rectangles that represent the filled area</returns>
            private static List<Rect> ProcessRectilinearStrokesToFillRectangles(IReadOnlyList<Line> strokes,
                Rect bounds)
            {
                var fillRects = new List<Rect>();

                if (strokes.Count == 0 || bounds.IsEmpty())
                    return fillRects;

                // For simple rectangular shapes (most common case)
                if (IsSimpleRectangle(strokes, bounds))
                {
                    // Create a rectangle that fills the interior (excluding the stroke boundary)
                    Rect interiorRect = bounds;
                    //new Rect(
                    //    bounds.X + 1,                                                                          
                    //    bounds.Y + 1,
                    //    Math.Max(0, bounds.Width - 2),
                    //    Math.Max(0, bounds.Height - 2));

                    if (!interiorRect.IsEmpty())
                        fillRects.Add(interiorRect);

                    return fillRects;
                }

                // For complex rectilinear polygons, use horizontal scanline approach
                return HorizontalScanlineFill(strokes, bounds);
            }

            /// <summary>
            ///     Determines if the strokes form a simple rectangle
            /// </summary>
            private static bool IsSimpleRectangle(IReadOnlyList<Line> strokes, Rect bounds)
            {
                if (strokes.Count != 4)
                    return false;

                List<Line> horizontalLines = strokes.Where(s => !s.Vertical).ToList();
                List<Line> verticalLines = strokes.Where(s => s.Vertical).ToList();

                if (horizontalLines.Count != 2 || verticalLines.Count != 2)
                    return false;

                // Check if we have top, bottom, left, and right edges
                bool hasTop = horizontalLines.Any(l => Math.Abs(l.PStart.Y - bounds.Top) < 0.5);
                bool hasBottom = horizontalLines.Any(l => Math.Abs(l.PStart.Y - bounds.Bottom) < 0.5);
                bool hasLeft = verticalLines.Any(l => Math.Abs(l.PStart.X - bounds.Left) < 0.5);
                bool hasRight = verticalLines.Any(l => Math.Abs(l.PStart.X - bounds.Right) < 0.5);

                return hasTop && hasBottom && hasLeft && hasRight;
            }

            /// <summary>
            ///     Fills rectilinear polygon using horizontal scanlines
            /// </summary>
            private static List<Rect> HorizontalScanlineFill(IReadOnlyList<Line> strokes, Rect bounds)
            {
                var fillRects = new List<Rect>();

                // Get all vertical edges (these will determine fill spans)
                List<Line> verticalEdges = strokes.Where(s => s.Vertical).ToList();

                if (verticalEdges.Count == 0)
                    return fillRects;

                // Process each integer Y coordinate within bounds
                for (int y = (int)Math.Ceiling(bounds.Top); y < (int)Math.Floor(bounds.Bottom); y++)
                {
                    var intersections = new List<double>();

                    // Find X coordinates where vertical edges intersect current scanline
                    foreach (Line edge in verticalEdges)
                    {
                        // Check if this vertical edge spans the current Y coordinate
                        double yMin = Math.Min(edge.PStart.Y, edge.PEnd.Y);
                        double yMax = Math.Max(edge.PStart.Y, edge.PEnd.Y);

                        if (y >= yMin && y < yMax) intersections.Add(edge.PStart.X); // Vertical line has constant X
                    }

                    // Sort intersections and create horizontal fill spans
                    intersections.Sort();

                    // Remove duplicates (in case of overlapping edges)
                    intersections = intersections.Distinct().ToList();

                    // Pair up intersections to create fill spans (inside-outside rule)
                    for (int i = 0; i < intersections.Count - 1; i += 2)
                        if (i + 1 < intersections.Count)
                        {
                            double xStart = intersections[i];
                            double xEnd = intersections[i + 1];

                            // Create fill rectangle for this span, excluding the boundary
                            double fillXStart = xStart;
                            double fillWidth = xEnd - fillXStart;

                            if (fillWidth > 0) fillRects.Add(new Rect(fillXStart, y, fillWidth, 1));
                        }
                }

                return fillRects;
            }
        }
    }
}