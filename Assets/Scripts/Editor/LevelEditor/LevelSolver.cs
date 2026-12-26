using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace ColorMatch.EditorTools
{
    /// <summary>Bàn dạng mảng 1 chiều (y = 0 ở dưới), -1 là ô trống.</summary>
    public static class LevelSolver
    {
        public const int Empty = -1;

        public struct Move
        {
            public int Cell;
            public int Color;
        }

        private sealed class Node
        {
            public int[] Board;
            public Node Parent;
            public Move Move;
            public int Score;
        }

        /// <summary>Loang 4 hướng, giống BoardModel.FloodFill.</summary>
        public static void Flood(int[] board, int width, int start, int color)
        {
            var from = board[start];
            if (from == Empty || from == color) return;

            var stack = new Stack<int>();
            board[start] = color;
            stack.Push(start);

            while (stack.Count > 0)
            {
                var i = stack.Pop();
                foreach (var n in Neighbors(i, width, board.Length))
                {
                    if (board[n] != from) continue;
                    board[n] = color;
                    stack.Push(n);
                }
            }
        }

        private static IEnumerable<int> Neighbors(int i, int width, int length)
        {
            if (i % width > 0) yield return i - 1;
            if (i % width < width - 1) yield return i + 1;
            if (i >= width) yield return i - width;
            if (i + width < length) yield return i + width;
        }

        public static List<int> RegionAnchors(int[] board, int width)
        {
            var anchors = new List<int>();
            var copy = (int[])board.Clone();

            for (var i = 0; i < copy.Length; i++)
            {
                if (copy[i] == Empty) continue;
                anchors.Add(i);
                Flood(copy, width, i, Empty);
            }

            return anchors;
        }

        public static bool IsSolved(int[] board, int target)
        {
            return board.Any(c => c != Empty) && board.All(c => c == Empty || c == target);
        }

        /// <summary>Số màu khác đích: mỗi nước xoá được tối đa 1 màu, nên đây là cận dưới.</summary>
        public static int LowerBound(int[] board, int target)
        {
            return board.Where(c => c != Empty && c != target).Distinct().Count();
        }

        /// <summary>Beam search. Trả về null nếu không tìm thấy hoặc người dùng bấm huỷ.</summary>
        public static List<Move> Solve(int[] start, int width, IReadOnlyList<int> palette, int target,
            int beamWidth, int maxDepth = 60, bool showProgress = true)
        {
            if (IsSolved(start, target)) return new List<Move>();

            var beam = new List<Node> { new Node { Board = start } };
            var seen = new HashSet<string> { Key(start) };

            try
            {
                for (var depth = 1; depth <= maxDepth && beam.Count > 0; depth++)
                {
                    var next = new List<Node>();

                    for (var b = 0; b < beam.Count; b++)
                    {
                        if (showProgress && b % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Đang giải",
                                $"Nước {depth} ({b}/{beam.Count})", (float)b / beam.Count))
                            return null;

                        var node = beam[b];
                        foreach (var anchor in RegionAnchors(node.Board, width))
                        {
                            foreach (var color in palette)
                            {
                                if (color == node.Board[anchor]) continue;

                                var board = (int[])node.Board.Clone();
                                Flood(board, width, anchor, color);
                                if (!seen.Add(Key(board))) continue;

                                var child = new Node
                                {
                                    Board = board,
                                    Parent = node,
                                    Move = new Move { Cell = anchor, Color = color },
                                };

                                if (IsSolved(board, target)) return Path(child);

                                child.Score = RegionAnchors(board, width).Count * 1000
                                              + LowerBound(board, target) * 500
                                              + board.Count(c => c != Empty && c != target);
                                next.Add(child);
                            }
                        }
                    }

                    beam = next.OrderBy(n => n.Score).Take(beamWidth).ToList();
                }

                return null;
            }
            finally
            {
                if (showProgress) EditorUtility.ClearProgressBar();
            }
        }

        private static string Key(int[] board)
        {
            return new string(board.Select(c => (char)(c + 2)).ToArray());
        }

        private static List<Move> Path(Node node)
        {
            var path = new List<Move>();
            for (; node.Parent != null; node = node.Parent)
                path.Add(node.Move);

            path.Reverse();
            return path;
        }
    }
}
