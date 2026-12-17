using Acrux.Controls;
using Acrux.Core.PropertySystem;
using Acrux.Core;

namespace Acrux.Extensions.SpaceEngineers
{
    /// <summary>Where a line of the game's sprite font sits inside a TextBlock taller than it.</summary>
    public static class SpaceEngineersTextBlock
    {
        public static readonly StyledProperty<VerticalAlignment> VerticalTextAlignmentProperty = TextBlock.VerticalTextAlignmentProperty;

        public static VerticalAlignment GetVerticalTextAlignment(TextBlock block) => block.VerticalTextAlignment;
        public static void SetVerticalTextAlignment(TextBlock block, VerticalAlignment value) => block.VerticalTextAlignment = value;
    }
}
