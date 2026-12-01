using Avalonia.Media;

namespace Consolonia.Controls.Brushes
{
    /// <summary>
    ///     The state of a <see cref="LineBrush" /> at one point in time: its inner brush and line styles.
    /// </summary>
    /// <remarks>
    ///     The render thread reads a <see cref="LineBrush" /> while the UI thread may change it. Reading
    ///     <see cref="LineBrush.Snapshot" /> once gives the render thread a brush and line styles that
    ///     belong together and do not change while a frame is drawn.
    /// </remarks>
    public sealed class LineBrushSnapshot
    {
        internal static readonly LineBrushSnapshot Empty = new(null, null);

        internal LineBrushSnapshot(IImmutableBrush brush, LineStyles lineStyle)
        {
            Brush = brush;
            LineStyle = lineStyle;
        }

        /// <summary>
        ///     The immutable form of <see cref="LineBrush.Brush" />, or <c>null</c> when the brush has none.
        /// </summary>
        public IImmutableBrush Brush { get; }

        /// <summary>
        ///     A copy of <see cref="LineBrush.LineStyle" />, or <c>null</c> when the brush has none. Do not
        ///     modify it.
        /// </summary>
        public LineStyles LineStyle { get; }

        public bool HasEdgeLineStyle()
        {
            return HasEdgeLineStyle(LineStyle);
        }

        internal static bool HasEdgeLineStyle(LineStyles lineStyle)
        {
            return lineStyle != null && (IsEdge(lineStyle.Left) || IsEdge(lineStyle.Top) ||
                                         IsEdge(lineStyle.Right) || IsEdge(lineStyle.Bottom));
        }

        private static bool IsEdge(LineStyle lineStyle)
        {
            return lineStyle is Brushes.LineStyle.Edge or Brushes.LineStyle.EdgeWide;
        }
    }
}
