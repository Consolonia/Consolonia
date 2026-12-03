namespace Consolonia.Core.Text.Fonts
{
    /// <summary>
    ///     The OpenType table tags the console typefaces answer for, each the big-endian value of its four ASCII
    ///     characters. One list for <see cref="ConsoleTypeface" />, which supplies the tables its glyph numbering
    ///     needs, and <see cref="ConsolePlatformTypeface" />, which supplies the rest and a fallback for any other
    ///     console typeface.
    /// </summary>
    internal static class FontTableTag
    {
        public const uint Cmap = 1668112752u; // 'cmap'
        public const uint Head = 1751474532u; // 'head'
        public const uint Hhea = 1751672161u; // 'hhea'
        public const uint Hmtx = 1752003704u; // 'hmtx'
        public const uint Maxp = 1835104368u; // 'maxp'
        public const uint Name = 1851878757u; // 'name'
        public const uint Os2 = 1330851634u; // 'OS/2'
        public const uint Post = 1886352244u; // 'post'
    }
}