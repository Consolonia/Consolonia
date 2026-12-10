namespace Consolonia.Core.Text.Fonts
{
    /// <summary>
    ///     Tags naming the OpenType font tables a console typeface makes up on request.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         An OpenType font file is a directory of tables, each found by a four-letter ASCII tag
    ///         such as <c>cmap</c>. A console has no font file, so when Avalonia asks a typeface for a
    ///         table by its tag (<c>TryGetTable</c>), <see cref="ConsoleTypeface" /> and
    ///         <see cref="ConsolePlatformTypeface" /> build one: just enough for Avalonia's text layout
    ///         and HarfBuzz to shape text and size glyphs in whole cells.
    ///     </para>
    ///     <para>
    ///         Each value is the tag's four characters read as a big-endian number, which is how
    ///         Avalonia passes it. The names are the tables' names in the OpenType specification:
    ///         https://learn.microsoft.com/typography/opentype/spec/otff#font-tables
    ///     </para>
    /// </remarks>
    internal static class FontTableTag
    {
        /// <summary>
        ///     <c>cmap</c>: which glyph number each character is drawn with. The console typeface numbers
        ///     glyphs itself, so it supplies this one.
        /// </summary>
        public const uint CharacterToGlyphMap = ('c' << 24) | ('m' << 16) | ('a' << 8) | 'p';

        /// <summary><c>head</c>: font-wide header; units per em, overall bounding box, version.</summary>
        public const uint FontHeader = ('h' << 24) | ('e' << 16) | ('a' << 8) | 'd';

        /// <summary><c>hhea</c>: horizontal layout header; ascent, descent, line gap, and the widest advance.</summary>
        public const uint HorizontalHeader = ('h' << 24) | ('h' << 16) | ('e' << 8) | 'a';

        /// <summary>
        ///     <c>hmtx</c>: each glyph's advance width (how far the pen moves after drawing it) and left
        ///     side bearing.
        /// </summary>
        public const uint HorizontalMetrics = ('h' << 24) | ('m' << 16) | ('t' << 8) | 'x';

        /// <summary>
        ///     <c>maxp</c>: maximum profile. Above all, how many glyphs the font has; glyph numbers at or
        ///     above that count are treated as missing.
        /// </summary>
        public const uint MaximumProfile = ('m' << 24) | ('a' << 16) | ('x' << 8) | 'p';

        /// <summary><c>name</c>: the font's names as people read them; family, style, full name.</summary>
        public const uint Naming = ('n' << 24) | ('a' << 16) | ('m' << 8) | 'e';

        /// <summary>
        ///     <c>OS/2</c>: OS/2 and Windows metrics; weight, width class, and the typographic ascent
        ///     and descent. The name comes from IBM OS/2, where the table started.
        /// </summary>
        public const uint Os2WindowsMetrics = ('O' << 24) | ('S' << 16) | ('/' << 8) | '2';

        /// <summary><c>post</c>: PostScript information; italic angle, underline position, fixed pitch.</summary>
        public const uint PostScript = ('p' << 24) | ('o' << 16) | ('s' << 8) | 't';
    }
}