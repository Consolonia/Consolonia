namespace Consolonia.Core.Drawing.PixelBufferImplementation
{
    public enum PixelTextDecoration : byte
    {
        Underline,

        /// <summary>Two underline decorations on the same text.</summary>
        DoubleUnderline,

        /// <summary>An underline whose StrokeDashArray dashes are no longer than the thickness.</summary>
        DottedUnderline,

        /// <summary>An underline with any other StrokeDashArray.</summary>
        DashedUnderline,

        Strikethrough
    }
}
