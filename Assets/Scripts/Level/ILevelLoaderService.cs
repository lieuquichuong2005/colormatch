using UnityEngine;

namespace ColorMatch
{
    public interface ILevelLoaderService
    {
        int LevelCount { get; }

        int GetResumeLevelIndex();

        LoadedLevel Load(int index, Transform parent);

        void Unload(LoadedLevel level);
    }
}
