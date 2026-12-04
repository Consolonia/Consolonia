using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Avalonia.Media;

namespace Consolonia.Core.Drawing.PixelBufferImplementation
{
    [SuppressMessage("ReSharper", "NotResolvedInText", MessageId = "Text")]
    [DebuggerDisplay("'{Symbol}' [{Color}]")]
    [JsonConverter(typeof(PixelForegroundConverter))]
    public readonly struct PixelForeground : IEquatable<PixelForeground>
    {
        public static readonly PixelForeground Default = new();

        public static readonly PixelForeground Space = new(Symbol.Space, Colors.Transparent);

        public static readonly PixelForeground Empty = new(Symbol.Empty, Colors.Transparent);

        public PixelForeground()
        {
            Symbol = Symbol.Space;
            Color = Colors.Transparent;
            Weight = null;
            Style = null;
            TextDecoration = null;
            UnderlineStyle = UnderlineStyle.Single;
        }

        public PixelForeground(Symbol symbol, Color color,
            FontWeight? weight = null, FontStyle? style = null,
            TextDecorationLocation? textDecoration = null,
            UnderlineStyle underlineStyle = UnderlineStyle.Single)
        {
            Symbol = symbol;
            Color = color;
            Weight = weight;
            Style = style;
            TextDecoration = textDecoration;
            // Normalized so equality ignores a style that isn't drawn.
            UnderlineStyle = textDecoration == TextDecorationLocation.Underline
                ? underlineStyle
                : UnderlineStyle.Single;
        }

#pragma warning disable CA1051 // Do not declare visible instance fields
        public readonly Symbol Symbol;
        public readonly Color Color;
        public readonly FontWeight? Weight;
        public readonly FontStyle? Style;
        public readonly TextDecorationLocation? TextDecoration;
        public readonly UnderlineStyle UnderlineStyle;
#pragma warning restore CA1051 // Do not declare visible instance fields

        public bool Equals(PixelForeground other)
        {
            return Symbol.Equals(other.Symbol) &&
                   Color.Equals(other.Color) &&
                   Weight == other.Weight &&
                   Style == other.Style &&
                   TextDecoration == other.TextDecoration &&
                   UnderlineStyle == other.UnderlineStyle;
        }

        public PixelForeground Shade()
        {
            return new PixelForeground(Symbol, Color.Shade(), Weight, Style, TextDecoration, UnderlineStyle);
        }

        public PixelForeground Brighten()
        {
            return new PixelForeground(Symbol, Color.Brighten(), Weight, Style, TextDecoration, UnderlineStyle);
        }

        public PixelForeground Blend(PixelForeground pixelAboveForeground)
        {
            //todo: check default(char) is there
            Symbol symbolAbove = pixelAboveForeground.Symbol;

            if (pixelAboveForeground.IsTransparent)
                // if pixelAbove is transparent then the foreground below should be unchanged.
                return this;

            return new PixelForeground(Symbol.Blend(ref symbolAbove),
                pixelAboveForeground.Color,
                pixelAboveForeground.Weight ?? Weight,
                pixelAboveForeground.Style ?? Style,
                pixelAboveForeground.TextDecoration ?? TextDecoration,
                pixelAboveForeground.TextDecoration != null ? pixelAboveForeground.UnderlineStyle : UnderlineStyle);
        }

        public override bool Equals([NotNullWhen(true)] object obj)
        {
            return obj is PixelForeground other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Symbol, Color, (int)(Weight ?? FontWeight.Normal), (int)(Style ?? FontStyle.Normal),
                TextDecoration, UnderlineStyle);
        }

        public static bool operator ==(PixelForeground left, PixelForeground right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PixelForeground left, PixelForeground right)
        {
            return !left.Equals(right);
        }

        /// <summary>
        ///     True if this foreground draws nothing: it has no symbol, or its color is fully transparent.
        ///     Blending it over another foreground leaves that foreground unchanged.
        /// </summary>
        public bool IsTransparent => Color.A == 0x0 || Symbol.IsEmpty;

        [Obsolete("Use IsTransparent.")]
        public bool IsNothingToDraw()
        {
            return IsTransparent;
        }
    }
}