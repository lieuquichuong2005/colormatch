using System.Collections.Generic;
using QuiChuong2005;

namespace ColorMatch
{
    public interface IColorMatchLevelConfig : ILevelConfig
    {
        BlockColor TargetColor { get; }

        int MaxMoves { get; }

        int ParMoves { get; }

        IReadOnlyList<BlockColor> Palette { get; }
    }
}
