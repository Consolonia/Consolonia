using Avalonia;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     A box border: which sides exist, and which corners are rounded.
    /// </summary>
    /// <param name="Rect">The rectangle through the border cells: the right and bottom lines are drawn at Right and Bottom.</param>
    internal sealed record BorderShape(Rect Rect, BorderSides Sides, RoundedCorners Corners);

    internal readonly record struct BorderSides(bool Left, bool Top, bool Right, bool Bottom)
    {
        public static readonly BorderSides All = new(true, true, true, true);
    }

    internal readonly record struct RoundedCorners(bool TopLeft, bool TopRight, bool BottomRight, bool BottomLeft)
    {
        public static RoundedCorners From(RoundedRect rect)
        {
            return new RoundedCorners(IsRounded(rect.RadiiTopLeft), IsRounded(rect.RadiiTopRight),
                IsRounded(rect.RadiiBottomRight), IsRounded(rect.RadiiBottomLeft));
        }

        private static bool IsRounded(Vector radii)
        {
            return radii is { X: > 0, Y: > 0 };
        }
    }
}
