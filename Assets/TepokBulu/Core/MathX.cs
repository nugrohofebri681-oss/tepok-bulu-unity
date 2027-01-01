using System;
using System.Numerics;

namespace TepokBulu.Core
{
    /// <summary>Engine-free maths helpers. Axes match Unity: x right, y up, z forward.</summary>
    public static class MathX
    {
        public const float Gravity = 9.81f;
        public static readonly Vector3 Up = Vector3.UnitY;

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Ease(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>Frame-rate independent smoothing factor.</summary>
        public static float Damp(float rate, float dt) => 1f - MathF.Exp(-dt * rate);
        public static float Hypot(float a, float b) => MathF.Sqrt(a * a + b * b);
        public static Vector3 Norm(Vector3 v, Vector3 fallback) => v.LengthSquared() < 1e-10f ? fallback : Vector3.Normalize(v);
        /// <summary>Part of v perpendicular to the unit vector n.</summary>
        public static Vector3 Reject(Vector3 v, Vector3 n) => v - n * Vector3.Dot(v, n);

        public static Quaternion FromTo(Vector3 a, Vector3 b)
        {
            a = Vector3.Normalize(a); b = Vector3.Normalize(b);
            float d = Vector3.Dot(a, b);
            if (d < -0.99999f)
            {
                Vector3 axis = Vector3.Cross(Vector3.UnitX, a);
                if (axis.LengthSquared() < 1e-6f) axis = Vector3.Cross(Vector3.UnitY, a);
                return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
            }
            Vector3 c = Vector3.Cross(a, b);
            return Quaternion.Normalize(new Quaternion(c, 1f + d));
        }

        /// <summary>Rotation whose local axes are the given orthonormal vectors (x = y cross z).</summary>
        public static Quaternion FromBasis(Vector3 x, Vector3 y, Vector3 z)
        {
            float t = x.X + y.Y + z.Z, s;
            Quaternion q;
            if (t > 0f) { s = MathF.Sqrt(t + 1f) * 2f; q = new Quaternion((y.Z - z.Y) / s, (z.X - x.Z) / s, (x.Y - y.X) / s, .25f * s); }
            else if (x.X > y.Y && x.X > z.Z) { s = MathF.Sqrt(1f + x.X - y.Y - z.Z) * 2f; q = new Quaternion(.25f * s, (y.X + x.Y) / s, (z.X + x.Z) / s, (y.Z - z.Y) / s); }
            else if (y.Y > z.Z) { s = MathF.Sqrt(1f + y.Y - x.X - z.Z) * 2f; q = new Quaternion((y.X + x.Y) / s, .25f * s, (z.Y + y.Z) / s, (z.X - x.Z) / s); }
            else { s = MathF.Sqrt(1f + z.Z - x.X - y.Y) * 2f; q = new Quaternion((z.X + x.Z) / s, (z.Y + y.Z) / s, .25f * s, (x.Y - y.X) / s); }
            return Quaternion.Normalize(q);
        }
    }

    /// <summary>Official court plan in metres, net on z = 0.</summary>
    public static class Court
    {
        public const float HalfLength = 6.70f, HalfSingles = 2.59f, HalfDoubles = 3.05f;
        public const float ShortService = 1.98f, NetCentre = 1.524f, NetPost = 1.55f;
        /// <summary>A shuttle touching the line is in.</summary>
        public const float LineTolerance = .03f;
        public static float NetHeight(float x) { float u = x / HalfDoubles; return NetCentre + (NetPost - NetCentre) * u * u; }
    }
}
