//DUPFINDER_ignore
//todo: this file is under refactoring. Restore the duplication finder

using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Consolonia.Controls.Brushes;
using Consolonia.Core.Drawing.PixelBufferImplementation;
using Consolonia.Core.Infrastructure;
using Consolonia.Core.InternalHelpers;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     Lines and boxes methods
    /// </summary>
    internal partial class DrawingContextImpl
    {
        private const byte VerticalStartPattern = 0b0010;
        private const byte VerticalLinePattern = 0b1010;
        private const byte VerticalEndPattern = 0b1000;
        private const byte HorizontalStartPattern = 0b0100;
        private const byte HorizontalLinePattern = 0b0101;
        private const byte HorizontalEndPattern = 0b0001;

        // these are magic values for mapping drawing of a line to escape instructions for text decorations around text.
        public const int UnderlineThickness = 10;
        public const int StrikethroughThickness = 11;

        private const int TopLeft = 0;
        private const int TopRight = 1;
        private const int BottomRight = 2;
        private const int BottomLeft = 3;

        private static readonly char[][] EdgeChars =
        [
            // LineStyle=Edge
            ['▕', '▁', '▏', '▔'],
            // LineStyle=EdgeWide
            ['▐', '▄', '▌', '▀']
        ];


        // top left, top right, bottom right, bottom left, 
        private static readonly char[][] EdgeCornerChars =
        [
            // LineStyle=Edge we don't draw chars for edge corners
            [char.MinValue, char.MinValue, char.MinValue, char.MinValue],
            // LineStyle=EdgeWide
            ['▗', '▖', '▘', '▝']
        ];

        public void DrawLine(IPen pen, Point p1, Point p2)
        {
            DrawLineInternal(pen, Line.CreateMyLine(p1, p2));
        }

        public void DrawGeometry(IBrush brush, IPen pen, IGeometryImpl geometry)
        {
            switch (geometry)
            {
                case Rectangle myRectangle:
                    Rect rect = myRectangle.Rect;
                    DrawRectangle(brush, pen, new RoundedRect(rect));
                    break;
                case Line myLine:
                    DrawLineInternal(pen, myLine);
                    break;
                case StreamGeometryImpl { Border: { } border }:
                    // Avalonia passes the border brush as the fill, without a pen
                    IBrush frameBrush = brush ?? pen?.Brush;
                    if (frameBrush is { Opacity: > 0 })
                        DrawBorder(frameBrush, pen, border);
                    break;
                case StreamGeometryImpl { RoundedRectangle: { } roundedRectangle } roundedGeometry:
                    // DrawRectangle paints solid colors without checking opacity, so hide invisible brushes here
                    IBrush fillBrush = brush is { Opacity: > 0 } && roundedGeometry.Fills.Count > 0 ? brush : null;
                    if (pen is not { Thickness: > 0, Brush.Opacity: > 0 })
                        DrawRectangle(fillBrush, null, new RoundedRect(CoverCells(roundedRectangle.Rect)));
                    else
                        DrawRectangle(fillBrush, pen, roundedRectangle);
                    break;
                case StreamGeometryImpl streamGeometry:
                {
                    // if we have fills to do and a brush with opacity
                    if (brush != null &&
                        brush.Opacity > 0 &&
                        streamGeometry.Fills.Count > 0)
                        foreach (Rectangle fill in streamGeometry.Fills)
                            // Investigate: Does the pen apply to rectangle or not?
                            DrawRectangle(brush, null, new RoundedRect(fill.Rect));

                    // if we have strokes to draw, and a valid pen 
                    if (pen != null &&
                        pen.Thickness > 0 &&
                        pen.Brush != null &&
                        pen.Brush.Opacity > 0 &&
                        streamGeometry.Strokes.Count > 0)
                    {
                        RectangleLinePosition[] strokePositions = InferStrokePositions(streamGeometry);
                        for (int iStroke = 0; iStroke < streamGeometry.Strokes.Count; iStroke++)
                        {
                            Line stroke = streamGeometry.Strokes[iStroke];
                            RectangleLinePosition strokePosition = strokePositions[iStroke];
                            if (strokePosition == RectangleLinePosition.Left)
                                DrawLineInternal(pen, stroke, RectangleLinePosition.Left);
                            else if (strokePosition == RectangleLinePosition.Right)
                                DrawLineInternal(pen, stroke, RectangleLinePosition.Right);
                            else if (strokePosition == RectangleLinePosition.Top)
                                DrawLineInternal(pen, stroke, RectangleLinePosition.Top);
                            else if (strokePosition == RectangleLinePosition.Bottom)
                                DrawLineInternal(pen, stroke, RectangleLinePosition.Bottom);
                        }
                    }
                }
                    break;
                default:
                    ConsoloniaPlatform.RaiseNotSupported(NotSupportedRequestCode.DrawGeometryNotSupported, this, brush,
                        pen, geometry);
                    break;
            }
        }

        /// <summary>
        ///     Draw a rectangle. Double and edge lines have no rounded corners.
        /// </summary>
        /// <remarks>
        ///     NOTE: Rect in avalonia has interesting semantics
        ///     Left and Top are INCLUSIVE
        ///     Right and Bottom are EXCLUSIVE.
        ///     So width=3 and height=3 means pixels at 0,1,2 even though Right = 4 and Bottom = 4
        ///     Bottom and Right cells should NOT be drawn into.
        /// </remarks>
        /// <param name="brush"></param>
        /// <param name="pen"></param>
        /// <param name="roundedRect"></param>
        /// <param name="boxShadows"></param>
        /// <exception cref="NotImplementedException"></exception>
        public void DrawRectangle(IBrush brush, IPen pen, RoundedRect roundedRect, BoxShadows boxShadows = new())
        {
            if (roundedRect.Rect.IsEmpty()) return;

            Rect rect = roundedRect.Rect;
            RoundedCorners corners = RoundedCorners.From(roundedRect);
            if (pen != null && brush != null)
            {
                // This is one of those places where Avalonia/Consolonia don't align well due to character nature of consolonia.
                //
                // in this case the Rectangle geometry passes us a rect that is 1 pixel smaller than the pen thickness
                // based on the brush we need to adjust
                // * single/doubleline brushes we need to expand the fill to be 1 pixel larger on each side
                // * Edge brushes we need to shrink the fill to be 1 pixel smaller on each side
                if (pen.Brush is LineBrush lineBrush && lineBrush.Snapshot.HasEdgeLineStyle())
                    // shrink fill so that edge pen can be drawn around it.
                    DrawRectangleInternal(brush, null,
                        new Rect(rect.Position.X + 1, rect.Position.Y + 1, rect.Width - 1, rect.Height - 1));
                else
                    // increase fill so that it includes the border pen.
                    DrawRectangleInternal(brush, null,
                        new Rect(rect.Position, new Size(rect.Size.Width + 1, rect.Size.Height + 1)));
                DrawRectangleInternal(null, pen, rect, corners, boxShadows);
            }
            else
            {
                // just draw the brush or pen 
                DrawRectangleInternal(brush, pen, rect, corners, boxShadows);
            }
        }


        /// <summary>
        ///     Expands to whole cells: Avalonia ends the background of a partial border halfway through the border cells.
        /// </summary>
        private static Rect CoverCells(Rect rect)
        {
            return new Rect(
                new Point(Math.Floor(rect.Left), Math.Floor(rect.Top)),
                new Point(Math.Ceiling(rect.Right), Math.Ceiling(rect.Bottom)));
        }

        private void DrawRectangleInternal(IBrush brush, IPen pen, Rect rect, RoundedCorners corners = default,
            BoxShadows boxShadows = new())
        {
            if (brush == null && pen == null) return; //this is simple Panel for example

            Rect rectangleRect = rect.TransformToAABB(Transform);
            if (boxShadows.Count > 0)
                foreach (BoxShadow boxShadow in boxShadows)
                    // BoxShadow none is OK
                    // aka offSetX=0, offSetY=0, color=Transparent
                    if (boxShadow.OffsetX != 0 ||
                        boxShadow.OffsetY != 0 ||
                        boxShadow.Color != Colors.Transparent)
                        ConsoloniaPlatform.RaiseNotSupported(
                            NotSupportedRequestCode.DrawingBoxShadowNotSupported, this, brush, pen, rect, boxShadows);

            if (brush is not null)
            {
                switch (brush)
                {
                    case VisualBrush:
                        throw new NotImplementedException();
                    case ISceneBrush sceneBrush:
                    {
                        ISceneBrushContent sceneBrushContent = sceneBrush.CreateContent();
                        sceneBrushContent?.Render(this, Matrix.Identity);
                        return;
                    }
                    case MoveConsoleCaretToPositionBrush moveBrush:
                    {
                        var head = rectangleRect.TopLeft.ToPixelPoint();
                        if (CurrentClip.ContainsExclusive(head) &&
                            _pixelBuffer.CellAt(head.X, head.Y).CaretStyle != moveBrush.CaretStyle)
                        {
                            // only be dirty if something changed
                            ConsoleWindowImpl.DirtyRegions.AddRect(new PixelRect(head, new PixelSize(1, 1)));
                            _pixelBuffer.Blend(head, new Pixel(moveBrush.CaretStyle));
                        }

                        return;
                    }
                }

                FillRectangleWithBrush(brush, rectangleRect.ToPixelRect());
            }

            if (pen is null
                or { Thickness: 0 }
                or { Brush: null }
                or { Brush: LineBrush { Snapshot.Brush: null } }) return;

            DrawBorder(pen.Brush, pen, new BorderShape(rect, BorderSides.All, corners));
        }

        private void DrawBorder(IBrush borderBrush, IPen pen, BorderShape border)
        {
            IBrush brush = ExtractBrushOrNullWithPlatformCheck(borderBrush, pen, out LineStyles lineStyles);
            if (brush == null)
                return;

            (Rect rect, BorderSides sides, RoundedCorners corners) = border;

            // the edges share one gradient that spans the whole rectangle
            var bounds = rect.TransformToAABB(Transform).ToPixelRect();

            Line top = TransformLineInternal(new Line(rect.TopLeft, false, (int)rect.Width));
            Line bottom = TransformLineInternal(new Line(rect.BottomLeft, false, (int)rect.Width));
            Line left = TransformLineInternal(new Line(rect.TopLeft, true, (int)rect.Height));
            Line right = TransformLineInternal(new Line(rect.TopRight, true, (int)rect.Height));

            bool hasRoom = top.Length > 0 && left.Length > 0;
            LineEnd topLeft = GetLineEnd(corners.TopLeft, sides.Top, sides.Left, lineStyles.Top, lineStyles.Left);
            LineEnd topRight = GetLineEnd(corners.TopRight, sides.Top, sides.Right, lineStyles.Top, lineStyles.Right);
            LineEnd bottomRight = GetLineEnd(corners.BottomRight, sides.Bottom, sides.Right, lineStyles.Bottom,
                lineStyles.Right);
            LineEnd bottomLeft = GetLineEnd(corners.BottomLeft, sides.Bottom, sides.Left, lineStyles.Bottom,
                lineStyles.Left);

            if (sides.Top)
                DrawStyledLine(top, RectangleLinePosition.Top, lineStyles.Top, brush, bounds, topLeft, topRight);
            if (sides.Bottom)
                DrawStyledLine(bottom, RectangleLinePosition.Bottom, lineStyles.Bottom, brush, bounds, bottomLeft,
                    bottomRight);
            if (sides.Left)
                DrawStyledLine(left, RectangleLinePosition.Left, lineStyles.Left, brush, bounds, topLeft, bottomLeft);
            if (sides.Right)
                DrawStyledLine(right, RectangleLinePosition.Right, lineStyles.Right, brush, bounds, topRight,
                    bottomRight);

            DrawRoundedCorner(topLeft, top.PStart, HorizontalStartPattern, VerticalStartPattern, lineStyles.Top,
                lineStyles.Left);
            DrawRoundedCorner(topRight, top.PEnd, HorizontalEndPattern, VerticalStartPattern, lineStyles.Top,
                lineStyles.Right);
            DrawRoundedCorner(bottomRight, bottom.PEnd, HorizontalEndPattern, VerticalEndPattern, lineStyles.Bottom,
                lineStyles.Right);
            DrawRoundedCorner(bottomLeft, bottom.PStart, HorizontalStartPattern, VerticalEndPattern,
                lineStyles.Bottom, lineStyles.Left);
            return;

            LineEnd GetLineEnd(bool rounded, bool hasHorizontal, bool hasVertical, LineStyle horizontalStyle,
                LineStyle verticalStyle)
            {
                if (!hasHorizontal || !hasVertical)
                    return LineEnd.Open;

                return rounded && hasRoom && CanRound(horizontalStyle, verticalStyle)
                    ? LineEnd.RoundedCorner
                    : LineEnd.Corner;
            }

            void DrawRoundedCorner(LineEnd lineEnd, Point position, byte horizontal, byte vertical,
                LineStyle horizontalStyle, LineStyle verticalStyle)
            {
                if (lineEnd != LineEnd.RoundedCorner)
                    return;

                var head = position.ToPixelPoint();
                int square = horizontalStyle == LineStyle.Block
                    ? BoxPattern.BlockPattern | horizontal | vertical
                    : BoxPattern.Merge(GetBoxPatternFromLineStyle(horizontal, horizontalStyle),
                        GetBoxPatternFromLineStyle(vertical, verticalStyle));
                var symbol = new Symbol((ushort)(square | BoxPattern.RoundedFlag));
                DrawLineSymbolAndMoveHead(ref head, false, in symbol, brush, bounds, 1);
            }
        }

        private static bool CanRound(LineStyle horizontalStyle, LineStyle verticalStyle)
        {
            if (horizontalStyle == LineStyle.Block || verticalStyle == LineStyle.Block)
                return horizontalStyle == verticalStyle;

            return HasArc(horizontalStyle) && HasArc(verticalStyle);

            // Unicode has only thin arcs. They connect to thick lines too, but not to double ones.
            static bool HasArc(LineStyle lineStyle)
            {
                return lineStyle is not (LineStyle.DoubleLine or LineStyle.Edge or LineStyle.EdgeWide);
            }
        }

        private static RectangleLinePosition[] InferStrokePositions(StreamGeometryImpl streamGeometry)
        {
            // infer rectangle hints by using focolpoint
            double focalPointX = streamGeometry.Strokes.Average(stroke =>
                stroke.PStart.X + Math.Abs(stroke.PStart.X - stroke.PEnd.X) / 2);
            double focalPointY = streamGeometry.Strokes.Average(stroke =>
                stroke.PStart.Y + Math.Abs(stroke.PStart.Y - stroke.PEnd.Y) / 2);
            var focalPoint = new Point(focalPointX, focalPointY);
            var strokePositions = new RectangleLinePosition[streamGeometry.Strokes.Count];

            for (int i = 0; i < streamGeometry.Strokes.Count; i++)
            {
                Line stroke = streamGeometry.Strokes[i];
                if (stroke.Bounds is { Width: 0, Height: 0 })
                {
                    // ignore zero length strokes
                    strokePositions[i] = RectangleLinePosition.Unknown;
                    continue;
                }

                if (stroke.Vertical)
                {
                    if (stroke.PStart.X <= focalPoint.X)
                        strokePositions[i] = RectangleLinePosition.Left;
                    else if (stroke.PStart.X >= focalPoint.X)
                        strokePositions[i] = RectangleLinePosition.Right;
                }
                else
                {
                    if (stroke.PStart.Y <= focalPoint.Y)
                        strokePositions[i] = RectangleLinePosition.Top;
                    else if (stroke.PStart.Y >= focalPoint.Y)
                        strokePositions[i] = RectangleLinePosition.Bottom;
                }
            }

            return strokePositions;
        }

        /// <summary>
        ///     Draw a straight horizontal line or vertical line
        /// </summary>
        /// <param name="pen">pen</param>
        /// <param name="line">line</param>
        private void DrawLineInternal(IPen pen, Line line)
        {
            if (pen.Thickness.IsNearlyEqual(0)) return;

            if (pen.Thickness.IsNearlyEqual(UnderlineThickness) || pen.Thickness.IsNearlyEqual(StrikethroughThickness))
            {
                if (line.Vertical)
                {
                    ConsoloniaPlatform.RaiseNotSupported(
                        NotSupportedRequestCode.VerticalTextDecorationNotSupported, this, pen, line);
                    return;
                }

                // horizontal lines with thickness larger than one are text decorations
                ApplyTextDecorationLineInternal(pen, line);
                return;
            }

            if (pen.Brush is MoveConsoleCaretToPositionBrush moveBrush)
            {
                //todo low: same code is above also
                var head = line.PStart.Transform(Transform).ToPixelPoint();
                if (CurrentClip.ContainsExclusive(head))
                {
                    _pixelBuffer.Blend(head, new Pixel(moveBrush.CaretStyle));
                    ConsoleWindowImpl.DirtyRegions.AddRect(
                        CurrentClip.Intersect(new PixelRect(head, new PixelSize(1, 1))));
                }

                return;
            }

            DrawLineInternal(pen, line, RectangleLinePosition.Unknown);
        }

        private void ApplyTextDecorationLineInternal(IPen pen, Line line)
        {
            line = TransformLineInternal(line);

            var rectToRefresh = new PixelRect(line.PStart.ToPixelPoint(), new PixelSize(line.Length, 1));
            PixelRect intersectRect = CurrentClip.Intersect(rectToRefresh);
            if (intersectRect.IsEmpty())
                return;

            PixelPoint head = intersectRect.TopLeft;

            bool isUnderline = pen.Thickness switch
            {
                UnderlineThickness => true,
                StrikethroughThickness => false,
                _ => throw new ArgumentOutOfRangeException($"Unsupported thickness {pen.Thickness}")
            };
            PixelTextDecoration textDecoration = isUnderline
                ? GetUnderline(pen.DashStyle)
                : PixelTextDecoration.Strikethrough;

            for (int x = intersectRect.X; x < intersectRect.Right; x++)
            {
                PixelForeground oldForeground = _pixelBuffer.CellAt(head.X, head.Y).Foreground;
                var newPixelForeground = new PixelForeground(oldForeground.Symbol,
                    oldForeground.Color,
                    oldForeground.Weight,
                    oldForeground.Style,
                    isUnderline && _underlinedSinceGlyphRun.ContainsExclusive(head)
                        ? PixelTextDecoration.DoubleUnderline
                        : textDecoration);
                _pixelBuffer.Blend(head, new Pixel(newPixelForeground));

                head = head.WithX(head.X + 1);
            }

            if (isUnderline)
                _underlinedSinceGlyphRun = intersectRect;

            ConsoleWindowImpl.DirtyRegions.AddRect(intersectRect);
        }

        // Dashes are in stroke-thickness units: "on" segments no longer than the thickness are dots.
        private static PixelTextDecoration GetUnderline(IDashStyle dashStyle)
        {
            IReadOnlyList<double> dashes = dashStyle?.Dashes;
            if (dashes is not { Count: > 0 })
                return PixelTextDecoration.Underline;

            for (int i = 0; i < dashes.Count; i += 2)
                if (dashes[i] > 1)
                    return PixelTextDecoration.DashedUnderline;
            return PixelTextDecoration.DottedUnderline;
        }

        private void FillRectangleWithBrush(IBrush brush, PixelRect pixelRect)
        {
            Pixel solidPixel = default;
            var solidColorBrush = brush as ISolidColorBrush;
            if (solidColorBrush != null)
            {
                Color solidColor = solidColorBrush.Color;
                if (solidColor is { A: 0 }) return;

                solidPixel = new Pixel(new PixelBackground(solidColor));
            }

            // fill rectangle with brush
            PixelRect targetRect = CurrentClip.Intersect(pixelRect);

            if (targetRect.IsEmpty())
                return;

            // The gradient is mapped onto the shape being filled, so it fills the shape regardless of how the
            // clip limits which cells are actually painted.
            PixelRect gradientBounds = pixelRect;

            for (ushort y = (ushort)targetRect.Y; y < (ushort)targetRect.Bottom; y++)
            for (ushort x = (ushort)targetRect.X; x < targetRect.Right; x++)
            {
                Pixel pixelAbove;
                if (solidColorBrush == null)
                {
                    Color backgroundColor = brush.ColorAt(new PixelPoint(x, y), gradientBounds);
                    pixelAbove = new Pixel(new PixelBackground(backgroundColor));
                }
                else
                {
                    pixelAbove = solidPixel;
                }

                _pixelBuffer.Blend(x, y, in pixelAbove);
            }

            ConsoleWindowImpl.DirtyRegions.AddRect(targetRect);
        }

        /// <summary>
        ///     Draw a rectangle line with corners
        /// </summary>
        /// <param name="pen">pen</param>
        /// <param name="line">line</param>
        /// <param name="linePosition">The relative rectangle line position</param>
        private void DrawLineInternal(IPen pen, Line line, RectangleLinePosition linePosition)
        {
            if (pen.Thickness == 0) return;

            line = TransformLineInternal(line);

            IBrush lineBrush =
                ExtractBrushOrNullWithPlatformCheck(pen.Brush, pen, out LineStyles lineStyles);
            if (lineBrush == null)
                return;

            LineStyle lineStyle = linePosition switch
            {
                RectangleLinePosition.Top => lineStyles.Top,
                RectangleLinePosition.Right => lineStyles.Right,
                RectangleLinePosition.Bottom => lineStyles.Bottom,
                RectangleLinePosition.Left => lineStyles.Left,
                _ => line.Vertical ? lineStyles.Left : lineStyles.Top
            };

            // edge characters depend on the side of the box, which a standalone line does not have
            if (linePosition == RectangleLinePosition.Unknown && lineStyle is LineStyle.Edge or LineStyle.EdgeWide)
                lineStyle = LineStyle.SingleLine;

            DrawStyledLine(line, linePosition, lineStyle, lineBrush, CurrentClip);
        }

        private void DrawStyledLine(Line line, RectangleLinePosition linePosition, LineStyle lineStyle, IBrush brush,
            PixelRect gradientBounds, LineEnd start = LineEnd.Corner, LineEnd end = LineEnd.Corner)
        {
            if (lineStyle is LineStyle.Edge or LineStyle.EdgeWide)
                DrawEdgeLine(line, linePosition, lineStyle, brush, gradientBounds, start, end);
            else
                DrawBoxLine(line, lineStyle, brush, gradientBounds, start, end);
        }

        private void DrawBoxLine(Line line, LineStyle lineStyle, IBrush brush, PixelRect gradientBounds,
            LineEnd start, LineEnd end)
        {
            var head = line.PStart.ToPixelPoint();
            byte pattern = line.Vertical ? VerticalLinePattern : HorizontalLinePattern;
            Symbol symbol;

            if (line.Length == 0)
            {
                // with one adjoining side, a half line merges with that side into a corner instead of a cross
                if (start != LineEnd.Open && end == LineEnd.Open)
                    pattern = line.Vertical ? VerticalStartPattern : HorizontalStartPattern;
                else if (start == LineEnd.Open && end != LineEnd.Open)
                    pattern = line.Vertical ? VerticalEndPattern : HorizontalEndPattern;

                symbol = new Symbol(GetBoxPatternFromLineStyle(pattern, lineStyle));
                DrawLineSymbolAndMoveHead(ref head, line.Vertical, in symbol, brush, gradientBounds, 1);
                return;
            }

            // DrawBorder draws rounded corners: merging a half line into one would make it square
            if (start == LineEnd.RoundedCorner)
            {
                head = line.Vertical ? head.WithY(head.Y + 1) : head.WithX(head.X + 1);
            }
            else
            {
                byte startPattern = line.Vertical ? VerticalStartPattern : HorizontalStartPattern;
                symbol = new Symbol(GetBoxPatternFromLineStyle(startPattern, lineStyle));
                DrawLineSymbolAndMoveHead(ref head, line.Vertical, in symbol, brush, gradientBounds, 1);
            }

            symbol = new Symbol(GetBoxPatternFromLineStyle(pattern, lineStyle));
            DrawLineSymbolAndMoveHead(ref head, line.Vertical, in symbol, brush, gradientBounds,
                line.Length - 1); //line

            if (end == LineEnd.RoundedCorner)
                return;

            pattern = line.Vertical ? VerticalEndPattern : HorizontalEndPattern;
            symbol = new Symbol(GetBoxPatternFromLineStyle(pattern, lineStyle));
            DrawLineSymbolAndMoveHead(ref head, line.Vertical, in symbol, brush, gradientBounds, 1); //ending
        }

        private void DrawEdgeLine(Line line, RectangleLinePosition linePosition, LineStyle lineStyle, IBrush brush,
            PixelRect gradientBounds, LineEnd start, LineEnd end)
        {
            if (line.Length == 0 && start != LineEnd.Open && end != LineEnd.Open)
                return;
            Symbol startSymbol;
            Symbol middleSymbol;
            Symbol endSymbol;
            int iStyle = lineStyle == LineStyle.Edge ? 0 : 1;

            switch (linePosition)
            {
                case RectangleLinePosition.Left:
                    startSymbol = new Symbol(EdgeCornerChars[iStyle][TopLeft]);
                    middleSymbol = new Symbol(EdgeChars[iStyle][(int)RectangleLinePosition.Left]);
                    endSymbol = new Symbol(EdgeCornerChars[iStyle][BottomLeft]);
                    break;
                case RectangleLinePosition.Top:
                    startSymbol = new Symbol(EdgeCornerChars[iStyle][TopLeft]);
                    middleSymbol = new Symbol(EdgeChars[iStyle][(int)RectangleLinePosition.Top]);
                    endSymbol = new Symbol(EdgeCornerChars[iStyle][TopRight]);
                    break;
                case RectangleLinePosition.Right:
                    startSymbol = new Symbol(EdgeCornerChars[iStyle][TopRight]);
                    middleSymbol = new Symbol(EdgeChars[iStyle][(int)RectangleLinePosition.Right]);
                    endSymbol = new Symbol(EdgeCornerChars[iStyle][BottomRight]);
                    break;
                case RectangleLinePosition.Bottom:
                    startSymbol = new Symbol(EdgeCornerChars[iStyle][BottomLeft]);
                    middleSymbol = new Symbol(EdgeChars[iStyle][(int)RectangleLinePosition.Bottom]);
                    endSymbol = new Symbol(EdgeCornerChars[iStyle][BottomRight]);
                    break;
                default:
                    throw new NotImplementedException("This shouldn't happen");
            }

            if (start == LineEnd.Open)
                startSymbol = middleSymbol;
            if (end == LineEnd.Open)
                endSymbol = middleSymbol;

            var head = line.PStart.ToPixelPoint();

            int length = line.Length;
            if (length == 0)
            {
                Symbol symbol = start == LineEnd.Open ? endSymbol : startSymbol;
                DrawLineSymbolAndMoveHead(ref head, line.Vertical, in symbol, brush, gradientBounds, 1);
                return;
            }

            DrawLineSymbolAndMoveHead(ref head, line.Vertical, in startSymbol, brush, gradientBounds, 1);
            DrawLineSymbolAndMoveHead(ref head, line.Vertical, in middleSymbol, brush, gradientBounds, length - 1);
            DrawLineSymbolAndMoveHead(ref head, line.Vertical, in endSymbol, brush, gradientBounds, 1);
        }

        /// <summary>
        ///     Transform line coordinates
        /// </summary>
        /// <param name="line"></param>
        /// <returns></returns>
        private Line TransformLineInternal(Line line)
        {
            if (!Transform.NoRotation())
                return ConsoloniaPlatform.RaiseNotSupported<Line>(
                    NotSupportedRequestCode.TransformLineWithRotationNotSupported, this, line);

            line = (Line)line.WithTransform(Transform);
            return line;
        }

        /// <summary>
        ///     Extract the painting brush from a line's brush, along with its line styles.
        /// </summary>
        /// <remarks>
        ///     The returned brush is the brush used to color the line cells. It may be a solid color brush or a
        ///     gradient brush; callers sample it per-cell via <see cref="BrushExtensions.ColorAt" />.
        /// </remarks>
        /// <param name="brush"></param>
        /// <param name="pen">The pen to report when the brush is not supported, if there is one.</param>
        /// <param name="lineStyles"></param>
        /// <returns>The painting brush, or <c>null</c> if the brush is not supported.</returns>
        private static IBrush ExtractBrushOrNullWithPlatformCheck(IBrush brush, IPen pen,
            out LineStyles lineStyles)
        {
            lineStyles = null;
            if (brush is not (LineBrush or ISolidColorBrush or IGradientBrush))
                return RaiseExtractColorFromPenNotSupported(pen, out lineStyles);

            if (brush is LineBrush lineBrush)
            {
                // Read the snapshot once: the UI thread can change the LineBrush while this frame renders.
                LineBrushSnapshot snapshot = lineBrush.Snapshot;
                lineStyles = snapshot.LineStyle ?? new LineStyles();
                brush = snapshot.Brush;

                // The inner brush was removed (e.g. its DynamicResource was released): nothing to draw.
                if (brush == null)
                    return null;
            }
            else
            {
                lineStyles = new LineStyles();
            }

            if (brush is ISolidColorBrush or IGradientBrush)
                return brush;

            // unwrapped brush is something we can't paint a line with (e.g. an image/visual brush)
            return RaiseExtractColorFromPenNotSupported(pen, out lineStyles);
        }

        private static IBrush RaiseExtractColorFromPenNotSupported(IPen pen, out LineStyles lineStyles)
        {
            (IBrush unsupportedBrush, lineStyles) = ConsoloniaPlatform.RaiseNotSupported<(IBrush, LineStyles)>(
                NotSupportedRequestCode.ExtractColorFromPenNotSupported, null, pen);
            return unsupportedBrush;
        }


        private static ushort GetBoxPatternFromLineStyle(byte pattern, LineStyle lineStyle)
        {
            switch (lineStyle)
            {
                case LineStyle.SingleLine:
                    return pattern;
                case LineStyle.DoubleLine:
                    return (ushort)((pattern << 4) | pattern);
                case LineStyle.ThickLine:
                    return (ushort)((pattern << 8) | pattern);
                case LineStyle.Block:
                    return BoxPattern.BlockPattern;
                case LineStyle.SingleLineDashed:
                    return (ushort)(BoxPattern.DashedFlag | pattern);
                case LineStyle.SingleLineDotted:
                    return (ushort)(BoxPattern.DottedFlag | pattern);
                case LineStyle.ThickLineDashed:
                    return (ushort)(BoxPattern.DashedFlag | (pattern << 8) | pattern);
                case LineStyle.ThickLineDotted:
                    return (ushort)(BoxPattern.DottedFlag | (pattern << 8) | pattern);
                default:
                    throw new ArgumentOutOfRangeException(nameof(lineStyle), lineStyle, null);
            }
        }

        /// <summary>
        ///     Draw a line symbol and move the head position.
        /// </summary>
        /// <remarks>
        ///     This moves the head position by count in the appropriate direction.
        /// </remarks>
        /// <param name="head">starting point IN PIXELPOINT COORDINATES THAT CAN BE NEGATIVE</param>
        /// <param name="isVertical">is vertical or horizontal head advancement</param>
        /// <param name="symbol">symbol to draw with</param>
        /// <param name="brush">brush to color the line with; sampled per-cell so gradients are supported</param>
        /// <param name="gradientBounds">the bounds a gradient brush is mapped onto</param>
        /// <param name="count">number of symbols to draw</param>
        private void DrawLineSymbolAndMoveHead(ref PixelPoint head, bool isVertical, in Symbol symbol, IBrush brush,
            PixelRect gradientBounds, int count)
        {
            PixelRect lineBounds = isVertical
                ? new PixelRect(head.X, head.Y, 1, count)
                : new PixelRect(head.X, head.Y, count, 1);
            PixelRect intersectLine = CurrentClip.Intersect(lineBounds);
            if (intersectLine.IsEmpty())
            {
                if (isVertical)
                    head = head.WithY(head.Y + count);
                else
                    head = head.WithX(head.X + count);
                return;
            }

            ushort lineStart = isVertical ? (ushort)intersectLine.Y : (ushort)intersectLine.X;
            ushort lineEnd = isVertical ? (ushort)intersectLine.Bottom : (ushort)intersectLine.Right;
            // adjust to the start of the intersected line
            if (isVertical)
                head = head.WithY(lineStart);
            else
                head = head.WithX(lineStart);

            for (ushort i = lineStart; i < lineEnd; i++)
            {
                Color lineColor = brush.ColorAt(head, gradientBounds);
                var newPixel = new Pixel(new PixelForeground(symbol, lineColor));

                _pixelBuffer.Blend(head, in newPixel);

                if (isVertical)
                    head = head.WithY(head.Y + 1);
                else
                    head = head.WithX(head.X + 1);
            }

            ConsoleWindowImpl.DirtyRegions.AddRect(intersectLine);
        }

        private enum LineEnd
        {
            Corner,
            RoundedCorner,
            Open // no adjoining side
        }
    }
}