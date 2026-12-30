using Acrux.Core;
using Acrux.Rendering;
using Acrux.Styling;

namespace Acrux.Controls
{
    /// <summary>
    /// Avalonia's Separator: a line between groups of controls, in any panel or among the items of a menu. The theme
    /// gives its thickness (Height) and colour (Background); a ControlTemplate can replace the line. In code, a menu
    /// takes one as a MenuItem whose Header is the Separator (or "-"); markup writes it straight among the items.
    /// </summary>
    public class Separator : TemplatedControl
    {
        static Separator()
        {
            StylePropertyRegistry.Global.RegisterType<Separator>(nameof(Separator));
        }

        public Separator()
        {
            IsHitTestVisible = false;
        }

        protected override void DrawSelf(RenderContext context)
        {
            BackgroundBrush background = Background;
            if (TemplateRoot == null && background != null)
                context.Fill(Bounds, background);
        }
    }
}
