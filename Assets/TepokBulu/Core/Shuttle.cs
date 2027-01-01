using System;
using System.Collections.Generic;
using System.Numerics;

namespace TepokBulu.Core
{
    public enum NetContact { None, Blocked, Cord }

    /// <summary>A complete flight, sampled at 120 Hz. Computing it up front lets players read where the shuttle will go.</summary>
    public sealed class Trajectory
    {
        public const float SampleRate = 120f;
        public readonly IReadOnlyList<Vector3> Points;
        public readonly float StartTime, EndTime, LaunchSpeed;
        public readonly int HitBy;
        public readonly NetContact Net;
        public ShotKind Kind;
        public bool IsServe;

        internal Trajectory(List<Vector3> points, float start, float speed, int by, NetContact net)
        { Points = points; StartTime = start; EndTime = start + (points.Count - 1) / SampleRate; LaunchSpeed = speed; HitBy = by; Net = net; }

        public Vector3 Landing => Points[Points.Count - 1];
        public Vector3 At(float time)
        {
            float u = MathX.Clamp((time - StartTime) * SampleRate, 0f, Points.Count - 1.001f); int i = (int)u;
            return Vector3.Lerp(Points[i], Points[Math.Min(i + 1, Points.Count - 1)], u - i);
        }
    }

    /// <summary>Gravity plus quadratic drag. A feather shuttle falls at about 6.7 m/s, which fixes the drag constant.</summary>
    public static class ShuttlePhysics
    {
        public const float TerminalSpeed = 6.7f;
        public const float Drag = MathX.Gravity / (TerminalSpeed * TerminalSpeed);
        const float Dt = 1f / 240f;

        public static Trajectory Fly(Vector3 from, Vector3 velocity, float time, int by)
        {
            var pts = new List<Vector3>(256) { from }; Vector3 p = from, v = velocity; var net = NetContact.None;
            for (int n = 0; n < 1500 && p.Y > .03f; n++)
            {
                v -= v * (Drag * v.Length() * Dt); v.Y -= MathX.Gravity * Dt;
                float z0 = p.Z; p += v * Dt;
                if (net == NetContact.None && z0 * p.Z <= 0f && z0 != p.Z && MathF.Abs(p.X) < Court.HalfDoubles)
                {
                    float top = Court.NetHeight(p.X);
                    if (p.Y < top - .028f) { net = NetContact.Blocked; p.Z = z0; v = new Vector3(v.X * .12f, v.Y * .1f, v.Z * -.05f); }
                    else if (p.Y < top + .012f) { net = NetContact.Cord; v = new Vector3(v.X * .3f, MathF.Abs(v.Y) * .1f + .5f, v.Z * .22f); }
                }
                if ((n & 1) == 1) pts.Add(p);
            }
            if (pts.Count < 2) pts.Add(p);
            return new Trajectory(pts, time, velocity.Length(), by, net);
        }

        /// <summary>Flight in its vertical plane: distance covered, and height when passing the net.</summary>
        public static void Arc(float speed, float angle, float height, float netDistance, out float range, out float netHeight)
        {
            float s = 0f, y = height, vs = speed * MathF.Cos(angle), vy = speed * MathF.Sin(angle); netHeight = -9f;
            for (int n = 0; n < 1400 && y > 0f; n++)
            {
                float k = Drag * MathX.Hypot(vs, vy) * Dt; vs -= vs * k; vy -= vy * k + MathX.Gravity * Dt;
                float p = s; s += vs * Dt; y += vy * Dt; if (p < netDistance && s >= netDistance) netHeight = y;
            }
            range = s;
        }
    }

    public enum ShotButton { Smash, Lob, Drop }
    public enum ShotKind { Smash, Drive, Clear, Lift, Drop, Net, ShortServe, HighServe }

    /// <summary>Finds the launch velocity that carries the shuttle from contact to a target and over the net.</summary>
    public static class ShotSolver
    {
        static void Profile(ShotKind k, out float startDegrees, out float margin)
        {
            switch (k)
            {
                case ShotKind.Clear: startDegrees = 36f; margin = .5f; break;
                case ShotKind.Lift: startDegrees = 50f; margin = .5f; break;
                case ShotKind.Drop: startDegrees = -4f; margin = .09f; break;
                case ShotKind.Net: startDegrees = 28f; margin = .05f; break;
                case ShotKind.ShortServe: startDegrees = 12f; margin = .05f; break;
                case ShotKind.HighServe: startDegrees = 56f; margin = .5f; break;
                default: startDegrees = 1f; margin = .1f; break;
            }
        }
        static float Bisect(float lo, float hi, Func<float, bool> goHigher) { for (int i = 0; i < 20; i++) { float m = (lo + hi) * .5f; if (goHigher(m)) lo = m; else hi = m; } return (lo + hi) * .5f; }

        /// <param name="smashSpeed">Racket-driven launch speed in m/s, used only for smashes.</param>
        /// <param name="netError">Height error at the net in metres. Negative values can put the shuttle into the net.</param>
        public static Vector3 Solve(Vector3 from, float targetX, float targetZ, ShotKind kind, float smashSpeed = 0f, float netError = 0f)
        {
            float dx = targetX - from.X, dz = targetZ - from.Z, d = MathX.Hypot(dx, dz), sn = d * MathF.Abs(from.Z) / (MathF.Abs(from.Z) + MathF.Abs(targetZ)), top = Court.NetCentre + .012f, angle, speed = smashSpeed;
            float Range(float v, float a) { ShuttlePhysics.Arc(v, a, from.Y, sn, out float r, out _); return r; }
            float AtNet(float v, float a) { ShuttlePhysics.Arc(v, a, from.Y, sn, out _, out float h); return h; }
            if (kind == ShotKind.Smash)
            {
                angle = Bisect(-1.1f, .12f, a => Range(smashSpeed, a) < d); float need = top + .07f + netError;
                if (AtNet(speed, angle) < need) angle = Bisect(angle, .5f, a => AtNet(smashSpeed, a) < need);
            }
            else
            {
                Profile(kind, out float deg, out float margin); angle = 0f;
                for (; deg < 82f; deg += 3f) { angle = deg * MathF.PI / 180f; float a = angle; speed = Bisect(1.5f, 95f, v => Range(v, a) < d); if (AtNet(speed, angle) > top + margin + netError) break; }
            }
            return new Vector3(dx / d * MathF.Cos(angle) * speed, MathF.Sin(angle) * speed, dz / d * MathF.Cos(angle) * speed);
        }
    }
}
