using Avalonia.Controls;
using Consolonia.Core.Infrastructure;

namespace Consolonia.Gallery.Gallery.GalleryViews
{
    public partial class GalleryShapes : UserControl
    {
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
        }
    }
}
