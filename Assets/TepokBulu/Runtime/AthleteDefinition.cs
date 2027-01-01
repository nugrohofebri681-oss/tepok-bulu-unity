using TepokBulu.Core;
using UnityEngine;

namespace TepokBulu
{
    public static class NumericsBridge
    {
        public static Vector3 U(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Quaternion U(this System.Numerics.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
        public static System.Numerics.Vector3 N(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
    }

    /// <summary>One selectable athlete. To upgrade the art, point Model and Material at a new rigged character.</summary>
    [CreateAssetMenu(menuName = "Tepok Bulu/Athlete")]
    public sealed class AthleteDefinition : ScriptableObject
    {
        public string displayName = "Atlet"; public string country = "INA"; public string style = "Penyerang"; public bool female, rival;
        [Range(1.5f, 2.05f)] public float height = 1.8f;
        [Range(50, 100)] public int speed = 85, power = 85, control = 85, stamina = 85;
        public GameObject model; public Material material; public Color accent = Color.red, racketColor = Color.red;
        public AthleteStats Stats => new AthleteStats(speed, power, control, stamina, height);
        public string FirstName => displayName.Split(' ')[0];
    }
}
