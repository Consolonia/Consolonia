using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Consolonia.Core.Infrastructure;

namespace Consolonia.Gallery.Gallery.GalleryViews
{
    public partial class GalleryShapes : UserControl
    {
        private int _clicks;

        static GalleryShapes()
        {
            // The gallery throws on unsupported drawing. This page shows it: such a shape stays empty.
            ConsoloniaPlatform.NotSupported += request =>
            {
                if (request.ErrorCode == NotSupportedRequestCode.DrawGeometryNotSupported)
                    request.SetHandled();
            };
        }

        public GalleryShapes()
        {
            InitializeComponent();

            // Cells are twice as tall as wide: rotating in square units keeps the content from skewing.
            var rotation = new RotateTransform();
            var turn = new TransformGroup
            {
                Children = [new ScaleTransform(1, 2), rotation, new ScaleTransform(1, 0.5)]
            };
            Angle.ValueChanged += (_, args) => rotation.Angle = args.NewValue;
            foreach (Panel panel in Tiles.GetLogicalDescendants().OfType<Panel>()
                         .Where(panel => panel.Classes.Contains("turn")))
                panel.RenderTransform = turn;
        }

        private void OnButtonClick(object sender, RoutedEventArgs e)
        {
            ((Button)sender).Content = $"Clicks: {++_clicks}";
        }
    }
}
