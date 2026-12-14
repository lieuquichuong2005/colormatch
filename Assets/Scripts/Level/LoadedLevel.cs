using UnityEngine.Tilemaps;

namespace ColorMatch
{
    public sealed class LoadedLevel
    {
        public int Index { get; }
        public IColorMatchLevelConfig Config { get; }
        public ColorMatchLevelConfig Instance { get; }
        public Tilemap Tilemap { get; }

        public BoardModel InitialBoard { get; }

        public LoadedLevel(int index, IColorMatchLevelConfig config, ColorMatchLevelConfig instance, Tilemap tilemap,
            BoardModel initialBoard)
        {
            Index = index;
            Config = config;
            Instance = instance;
            Tilemap = tilemap;
            InitialBoard = initialBoard;
        }
    }
}
