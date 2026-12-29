using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Core.InternalHelpers;

namespace Consolonia.Core.Drawing
{
    internal class Line : ITransformedGeometryImpl
    {
        public Line(Point pStart, bool vertical, int length, IGeometryImpl sourceGeometry = default,
            Matrix transform = default)
        {
            PStart = pStart;
            Vertical = vertical;
            Length = length;
            SourceGeometry = sourceGeometry!; // todo: check why sometimes is goes nullable?
            Transform = transform;
            From = PStart;
            To = PEnd;
        }

        public Line(Point pStart, Point pEnd, IGeometryImpl sourceGeometry = default, Matrix transform = default)
        {
            pStart = new Point(pStart.X, pStart.Y);
            PStart = pStart;
            pEnd = new Point(pEnd.X, pEnd.Y);
            if (!(pStart.X.IsNearlyEqual(pEnd.X) || pStart.Y.IsNearlyEqual(pEnd.Y)))
                Debug.WriteLine("Consolonia can only draw horizontal or vertical lines");
            Vertical = pStart.X.IsNearlyEqual(pEnd.X);
            Length = Vertical ? (int)Math.Abs(pStart.Y - pEnd.Y) : (int)Math.Abs(pStart.X - pEnd.X);
            SourceGeometry = sourceGeometry!;
            Transform = transform;
            From = PStart;
            To = PEnd;
        }

        /// <summary>The start as requested. <see cref="PStart" /> and <see cref="PEnd" /> flatten a diagonal.</summary>
        public Point From { get; private init; }

        public Point To { get; private init; }

        public bool IsDiagonal => !From.X.IsNearlyEqual(To.X) && !From.Y.IsNearlyEqual(To.Y);

        public Point PStart { get; }

        public Point PEnd => Vertical ? PStart.WithY(PStart.Y + Length) : PStart.WithX(PStart.X + Length);
        public bool Vertical { get; }
        public int Length { get; }

        public Rect GetRenderBounds(IPen pen)
        {
            if (IsDiagonal)
                return new Rect(From, To).Normalize().Inflate((pen?.Thickness ?? 0) / 2);

            // A line covers whole cells. Avalonia does not draw geometry with empty render bounds.
            return new Rect(PStart, PEnd + new Vector(1, 1))
                .Union(new Rect(PStart, PEnd).Inflate((pen?.Thickness ?? 0) / 2));
        }

        public bool FillContains(Point point)
        {
            if (Vertical)
                return point.Y.IsNearlyEqual(PStart.Y)
                       && point.X >= PStart.X
                       && point.X < PStart.X + Length;

            return point.X.IsNearlyEqual(PStart.X)
                   && point.Y >= PStart.Y
                   && point.Y < PStart.Y + Length;
        }

        public IGeometryImpl Intersect(IGeometryImpl geometry)
        {
            throw new NotImplementedException();
        }

        public bool StrokeContains(IPen pen, Point point)
        {
            return false; //todo: why is this called when hit test is false?
        }

        public ITransformedGeometryImpl WithTransform(Matrix transform)
        {
            if (!transform.NoRotation())
                throw new NotSupportedException();

            Point pStart = PStart.Transform(transform);
            Point pEnd = PEnd.Transform(transform);

            (double vectorX, double vectorY) = pStart - pEnd;
            return new Line(pStart,
                Vertical,
                (int)Math.Abs(vectorX + vectorY) /*always vertical or horizontal*/,
                this,
                transform)
            {
                From = From.Transform(transform),
                To = To.Transform(transform)
            };
        }

        public bool TryGetPointAtDistance(double distance, out Point point)
        {
            throw new NotImplementedException();
        }

        public bool TryGetPointAndTangentAtDistance(double distance, out Point point, out Point tangent)
        {
            throw new NotImplementedException();
        }

        public bool TryGetSegment(double startDistance, double stopDistance, bool startOnBeginFigure,
            out IGeometryImpl segmentGeometry)
        {
            throw new NotImplementedException();
        }

        public Rect Bounds => IsDiagonal ? GetRenderBounds(null) : new Rect(PStart, PEnd);

        public double ContourLength => Length * 2;
        public IGeometryImpl SourceGeometry { get; }
        public Matrix Transform { get; }

        public IGeometryImpl GetWidenedGeometry(IPen pen)
        {
            throw new NotImplementedException();
        }

        public static Line CreateMyLine(Point p1, Point p2)
        {
            (Point from, Point to) = (p1, p2);
            (double x, double y) = p2 - p1;
            // ReSharper disable once InvertIf
            if (p1.X > p2.X || p1.Y > p2.Y)
            {
                p1 = p2;
                (x, y) = (-x, -y); //todo: move this to constructor
            }

            // ReSharper disable once PatternIsRedundant todo: fix
            bool vertical = x is 0 or 0d;
            return new Line(p1, vertical, (int)(vertical ? y : x)) { From = from, To = to };
        }
    }
}