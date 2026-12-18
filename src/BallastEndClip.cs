using System.Collections.Generic;
using UnityEngine;

namespace TrestleWorkshop
{
    internal struct BallastEnd
    {
        public Vector3 Position;
        public Vector3 IntoBridge;

        public BallastEnd(Vector3 position, Vector3 next)
        {
            Position = position;
            Vector3 delta = next - position;
            IntoBridge = new Vector3(delta.x, 0f, delta.z).normalized;
        }

        public bool IsNear(Vector3 point)
        {
            Vector3 offset = point - Position;
            float along = Vector3.Dot(offset, IntoBridge);
            float across = offset.x * IntoBridge.z - offset.z * IntoBridge.x;
            return Mathf.Abs(offset.y) < 3f && Mathf.Abs(along) < 9f && Mathf.Abs(across) < 5f;
        }

        public float DistanceIntoBridge(Vector3 point)
        {
            return Vector3.Dot(point - Position, IntoBridge);
        }

        public static int ClipTriangle(int[] triangle, float[] distance, int[] result, BallastVertexBuffer buffer)
        {
            int count = 0;
            int previous = 2;
            for (int current = 0; current < 3; current++)
            {
                float a = distance[previous];
                float b = distance[current];
                if ((a < 0f && b > 0f) || (a > 0f && b < 0f))
                    result[count++] = buffer.Interpolate(triangle[previous], triangle[current], a / (a - b));
                if (b <= 0f)
                    result[count++] = triangle[current];
                previous = current;
            }
            return count;
        }
    }

    internal sealed class BallastVertexBuffer
    {
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector4> tangents = new List<Vector4>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<Vector4>[] uv = new List<Vector4>[8];

        public BallastVertexBuffer(Mesh source)
        {
            source.GetVertices(positions);
            source.GetNormals(normals);
            source.GetTangents(tangents);
            source.GetColors(colors);
            for (int channel = 0; channel < uv.Length; channel++)
            {
                uv[channel] = new List<Vector4>();
                source.GetUVs(channel, uv[channel]);
            }
        }

        public int Interpolate(int a, int b, float t)
        {
            int index = positions.Count;
            positions.Add(Vector3.LerpUnclamped(positions[a], positions[b], t));
            if (normals.Count != 0)
                normals.Add(Vector3.LerpUnclamped(normals[a], normals[b], t));
            if (tangents.Count != 0)
                tangents.Add(Vector4.LerpUnclamped(tangents[a], tangents[b], t));
            if (colors.Count != 0)
                colors.Add(Color32.LerpUnclamped(colors[a], colors[b], t));
            foreach (List<Vector4> channel in uv)
                if (channel.Count != 0)
                    channel.Add(Vector4.LerpUnclamped(channel[a], channel[b], t));
            return index;
        }

        public void Apply(Mesh mesh)
        {
            if (positions.Count > 65535 && mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            if (normals.Count != 0)
                mesh.SetNormals(normals);
            if (tangents.Count != 0)
                mesh.SetTangents(tangents);
            if (colors.Count != 0)
                mesh.SetColors(colors);
            for (int channel = 0; channel < uv.Length; channel++)
                if (uv[channel].Count != 0)
                    mesh.SetUVs(channel, uv[channel]);
        }
    }
}

