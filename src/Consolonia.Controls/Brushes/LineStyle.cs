using System;

// ReSharper disable CheckNamespace

namespace Consolonia.Controls.Brushes
{
    /// <summary>
    ///     Represents the style of a line.
    /// </summary>
    public enum LineStyle
    {
        SingleLine = 0,
        DoubleLine,

        /// <summary>A solid block that fills the cell.</summary>
        Block,

        [Obsolete("Use Block for the same look, or ThickLine for a thick line.")]
        Bold = Block,
        Edge,
        EdgeWide,
        SingleLineDashed,
        SingleLineDotted,
        ThickLine,
        ThickLineDashed,
        ThickLineDotted
    }
}