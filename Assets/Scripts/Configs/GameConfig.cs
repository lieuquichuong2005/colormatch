using UnityEngine;

namespace ColorMatch
{
    public interface IGameConfig
    {
        string SplashSceneName { get; }
        string LevelSceneName { get; }
        float MinSplashSeconds { get; }
        int TargetFrameRate { get; }

        BlockTileSet BlockTileSet { get; }

        float FillWaveDelay { get; }

        float BlockPopDuration { get; }

        float BlockFillRatio { get; }

        bool TryGetBlockSprite(BlockColor color, out Sprite sprite);
    }

    [CreateAssetMenu(menuName = "ColorMatch/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject, IGameConfig
    {
        [Header("Scenes")]
        [SerializeField]
        private string _splashSceneName = "SplashScene";

        [SerializeField]
        private string _levelSceneName = "LevelScene";

        [SerializeField, Min(0f)]
        private float _minSplashSeconds = 1f;

        [SerializeField]
        private int _targetFrameRate = 60;

        [Header("Board")]
        [SerializeField]
        private BlockTileSet _blockTileSet;

        [SerializeField, Min(0f)]
        private float _fillWaveDelay = 0.045f;

        [SerializeField, Min(0.01f)]
        private float _blockPopDuration = 0.18f;

        [SerializeField, Range(0.5f, 1f)]
        private float _blockFillRatio = 0.92f;

        public string SplashSceneName => _splashSceneName;
        public string LevelSceneName => _levelSceneName;
        public float MinSplashSeconds => _minSplashSeconds;
        public int TargetFrameRate => _targetFrameRate;
        public BlockTileSet BlockTileSet => _blockTileSet;
        public float FillWaveDelay => _fillWaveDelay;
        public float BlockPopDuration => _blockPopDuration;
        public float BlockFillRatio => _blockFillRatio;

        public bool TryGetBlockSprite(BlockColor color, out Sprite sprite)
        {
            sprite = null;
            return _blockTileSet != null && _blockTileSet.TryGetSprite(color, out sprite);
        }
    }
}
