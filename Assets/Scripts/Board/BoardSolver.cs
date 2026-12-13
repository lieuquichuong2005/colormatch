using System.Collections.Generic;

namespace ColorMatch
{
    public static class BoardSolver
    {
        public static int EstimateMoves(BoardModel board, IReadOnlyList<BlockColor> palette, BlockColor target,
            int maxSteps = 500)
        {
            if (board == null || board.CellCount == 0 || palette == null || palette.Count == 0)
                return 0;

            var current = board.Clone();
            var moves = 0;

            while (!current.IsUniform(target) && moves < maxSteps)
            {
                var regions = current.GetRegions();

                if (regions.Count == 1)
                {
                    current.FloodFill(regions[0].Anchor, target);
                    moves++;
                    break;
                }

                BoardModel best = null;
                var bestScore = int.MaxValue;

                foreach (var region in regions)
                {
                    foreach (var color in palette)
                    {
                        if (color == region.Color)
                            continue;

                        var candidate = current.Clone();
                        candidate.FloodFill(region.Anchor, color);

                        var score = candidate.CountRegions() * 2 + (color == target ? 0 : 1);
                        if (score >= bestScore)
                            continue;

                        bestScore = score;
                        best = candidate;
                    }
                }

                if (best == null)
                    break;

                current = best;
                moves++;
            }

            return moves;
        }
    }
}
