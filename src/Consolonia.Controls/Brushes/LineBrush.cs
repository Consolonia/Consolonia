using Avalonia;
using Avalonia.Animation;
using Avalonia.Media;
using Avalonia.Threading;

// ReSharper disable CheckNamespace
namespace Consolonia.Controls.Brushes
{
    /// <summary>
    ///     This brush will draw using a LineStyle
    /// </summary>
    /// <remarks>
    ///     Avalonia's compositor only accepts brushes that are <see cref="IImmutableBrush" /> or its own
    ///     internal render resources, so a <see cref="LineBrush" /> reaches the render thread as it is, even
    ///     though it can still change. The render thread reads <see cref="Snapshot" /> instead: an immutable
    ///     copy of the inner brush and line styles that the UI thread replaces whenever either changes.
    /// </remarks>
    public class LineBrush : Animatable, IImmutableBrush
    {
        public static readonly StyledProperty<IBrush> BrushProperty =
            AvaloniaProperty.Register<LineBrush, IBrush>(
                ControlUtils.GetStyledPropertyName() /*todo: re-use this method everywhere*/);

        public static readonly StyledProperty<LineStyles> LineStyleProperty =
            AvaloniaProperty.Register<LineBrush, LineStyles>(ControlUtils.GetStyledPropertyName());

        private volatile LineBrushSnapshot _snapshot = LineBrushSnapshot.Empty;

        static LineBrush()
        {
            // Enable animating a LineBrush (e.g. an animated Border.BorderBrush) by interpolating its inner brush.
            LineBrushAnimator.EnsureRegistered();

            BrushProperty.Changed.AddClassHandler<LineBrush>((brush, args) =>
            {
                if (args.OldValue is AvaloniaObject oldBrush)
                    oldBrush.PropertyChanged -= brush.OnUnderlyingBrushPropertyChanged;

                if (args.NewValue is AvaloniaObject newBrush)
                    newBrush.PropertyChanged += brush.OnUnderlyingBrushPropertyChanged;

                brush._snapshot = new LineBrushSnapshot(
                    args.GetNewValue<IBrush>()?.ToImmutable(), brush._snapshot.LineStyle);
            });
            LineStyleProperty.Changed.AddClassHandler<LineBrush>((brush, args) =>
                brush._snapshot = new LineBrushSnapshot(
                    brush._snapshot.Brush, args.GetNewValue<LineStyles>()?.Clone()));
        }

        public LineBrush()
        {
            if (Brush is AvaloniaObject avaloniaObject)
                avaloniaObject.PropertyChanged += OnUnderlyingBrushPropertyChanged;

            _snapshot = new LineBrushSnapshot(Brush?.ToImmutable(), LineStyle?.Clone());
        }

        public IBrush Brush
        {
            get
            {
                if (Dispatcher.UIThread.CheckAccess())
                    return GetValue(BrushProperty);
                return _snapshot.Brush;
            }
            set => SetValue(BrushProperty, value);
        }

        public LineStyles LineStyle
        {
            get
            {
                if (Dispatcher.UIThread.CheckAccess())
                    return GetValue(LineStyleProperty);
                return _snapshot.LineStyle;
            }
            set => SetValue(LineStyleProperty, value);
        }

        /// <summary>
        ///     The inner brush and line styles as one immutable value. Safe to read from any thread; read it
        ///     once per use so the brush and line styles stay consistent.
        /// </summary>
        public LineBrushSnapshot Snapshot => _snapshot;

        //todo: how did it work without following 3 items? How should it work now, check avalonia. Search for B75ABC91-2CDD-4557-9201-16AC483C8D7B
        public double Opacity => 1;
        public ITransform Transform => null;
        public RelativePoint TransformOrigin => RelativePoint.TopLeft;

        private void OnUnderlyingBrushPropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
        {
            _snapshot = new LineBrushSnapshot(Brush?.ToImmutable(), _snapshot.LineStyle);
        }

        public bool HasEdgeLineStyle()
        {
            return LineBrushSnapshot.HasEdgeLineStyle(LineStyle);
        }
    }
}