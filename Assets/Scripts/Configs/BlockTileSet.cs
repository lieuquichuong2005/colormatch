using QuiChuong2005;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ColorMatch
{
    [CreateAssetMenu(menuName = "ColorMatch/Block Tile Set", fileName = "BlockTileSet")]
    public sealed class BlockTileSet : TileSetSO<BlockColor>
    {
        public bool TryGetSprite(BlockColor color, out Sprite sprite)
        {
            sprite = null;

            if (!TryGetTile(color, out var tile))
                return false;

            sprite = tile is Tile spriteTile ? spriteTile.sprite : null;
            return sprite != null;
        }
    }
}
