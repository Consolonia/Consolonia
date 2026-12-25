using Avalonia;

namespace Consolonia.Core.Drawing
{
    /// <summary>
    ///     A box border. The right and bottom lines are drawn at Rect.Right and Rect.Bottom.
    /// </summary>
    internal readonly record struct BorderShape(Rect Rect, BorderSides Sides, RoundedCorners Corners);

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
