namespace Consolonia.Core.Drawing.PixelBufferImplementation
{
    /// <summary>Used only when <see cref="PixelForeground.TextDecoration" /> is Underline.</summary>
    public enum UnderlineStyle : byte
    {
        Single = 0,

        /// <summary>Two underline decorations on the same text.</summary>
        Double,

        /// <summary>An underline with a StrokeDashArray of dots (dashes no longer than the thickness).</summary>
        Dotted,

        /// <summary>An underline with a StrokeDashArray of longer dashes.</summary>
        Dashed
    }
}
