using System;
using System.Numerics;

namespace TepokBulu.Core
{
    public enum PointReason { InCourt, UnreturnedServe, NetFault, ServeFault, Out }

    /// <summary>BWF rally scoring for one game of singles.</summary>
    public sealed class MatchRules
    {
        public readonly int Target, Cap;
        public readonly int[] Score = new int[2];
        public int Server { get; private set; }

        public MatchRules(int target, int firstServer) { Target = target; Cap = target == 21 ? 30 : target + Math.Max(3, target / 3 + 1); Server = firstServer; }

        /// <summary>Even scores serve from the server's right court, odd scores from the left.</summary>
        public bool ServeFromRight => (Score[Server] & 1) == 0;
        public void Award(int winner) { Score[winner]++; Server = winner; }
        public void Restore(int a, int b, int server) { Score[0] = a; Score[1] = b; Server = server; }
        public bool IsOver { get { int a = Score[0], b = Score[1], m = Math.Max(a, b); return m >= Target && (Math.Abs(a - b) >= 2 || m >= Cap); } }
        public int Winner => Score[0] > Score[1] ? 0 : 1;
        /// <summary>Player who wins the game with the next point, or -1.</summary>
        public int GamePoint { get { for (int i = 0; i < 2; i++) { int a = Score[i] + 1, b = Score[1 - i]; if (!IsOver && a >= Target && (a - b >= 2 || a >= Cap)) return i; } return -1; } }

        public static bool InSingles(Vector3 p) => MathF.Abs(p.X) <= Court.HalfSingles + Court.LineTolerance && MathF.Abs(p.Z) <= Court.HalfLength + Court.LineTolerance;
        /// <param name="boxSignX">World x sign of the service court that must receive the serve.</param>
        public static bool InServiceBox(Vector3 p, float boxSignX)
        {
            float z = MathF.Abs(p.Z), x = p.X * boxSignX, t = Court.LineTolerance;
            return x >= -t && x <= Court.HalfSingles + t && z >= Court.ShortService - t && z <= Court.HalfLength + t;
        }
    }
}
