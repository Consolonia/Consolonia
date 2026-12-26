// ReSharper disable CheckNamespace

namespace Consolonia.Controls.Brushes
{
    /// <summary>
    ///     Represents the style of a line.
    /// </summary>
    public enum LineStyle
    {
        Thin = 0,

        /// <summary>Another name for <see cref="Thin" />.</summary>
        SingleLine = Thin,
        DoubleLine = 1,
        Bold,
        Edge,
        EdgeWide,

        /// <summary>A solid block that fills the cell.</summary>
        Block,
        ThinDashed,
        ThinDotted,
        BoldDashed,
        BoldDotted
    }
}