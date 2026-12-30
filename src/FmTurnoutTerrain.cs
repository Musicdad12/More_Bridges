using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed class FmTurnoutTerrain
    {
        internal static readonly Vector3 Joint = new Vector3(6157.9644f, 155.6466f, 5535.4141f);
        private static readonly Vector2 Along = new Vector2(.6450225f, .7641636f);
        private static readonly Vector2 Across = new Vector2(.7641636f, -.6450225f);
        private static readonly Vector2 Minimum = new Vector2(6139f, 5518f);
        private static readonly Vector2 Maximum = new Vector2(6202f, 5580f);
        private readonly Dictionary<TerrainData, HeightPatch> patches = new Dictionary<TerrainData, HeightPatch>();

        private sealed class HeightPatch
        {
            public int x;
            public int z;
            public float[,] original;
            public float[,] raised;
        }

        public bool ApplyLoadedTerrain(Vector3 worldShift)
        {
            var expired = new List<TerrainData>();
            foreach (TerrainData data in patches.Keys)
                if (data == null)
                    expired.Add(data);
            foreach (TerrainData data in expired)
                patches.Remove(data);

            bool hasApproach = false;
            foreach (Terrain surface in Terrain.activeTerrains)
            {
                TerrainData data = surface.terrainData;
                if (data == null)
                    continue;
                Vector3 position = surface.GetPosition() - worldShift;
                if (!OverlapsApproach(data.size, position))
                    continue;

                Apply(data, position);
                TerrainCollider collider = surface.GetComponentInParent<TerrainCollider>();
                if (collider != null && collider.terrainData != null)
                    Apply(collider.terrainData, collider.transform.position - worldShift);

                Vector3 center = Joint + new Vector3(Along.x, 0f, Along.y) * 12f;
                if (surface.drawHeightmap && collider != null && collider.terrainData != null &&
                    center.x >= position.x && center.x < position.x + data.size.x &&
                    center.z >= position.z && center.z < position.z + data.size.z)
                    hasApproach |= patches.ContainsKey(data) && patches.ContainsKey(collider.terrainData);
            }
            return hasApproach;
        }

        private static bool OverlapsApproach(Vector3 size, Vector3 position)
        {
            return size.x > 0f && size.y > 0f && size.z > 0f &&
                position.x <= Maximum.x && position.x + size.x >= Minimum.x &&
                position.z <= Maximum.y && position.z + size.z >= Minimum.y;
        }

        private void Apply(TerrainData data, Vector3 position)
        {
            if (patches.ContainsKey(data) || data.heightmapResolution < 2 || !OverlapsApproach(data.size, position))
                return;

            Vector3 size = data.size;
            int last = data.heightmapResolution - 1;
            float dx = size.x / last;
            float dz = size.z / last;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((Minimum.x - position.x) / dx), 0, last);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((Minimum.y - position.z) / dz), 0, last);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((Maximum.x - position.x) / dx), 0, last);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((Maximum.y - position.z) / dz), 0, last);
            float[,] original = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            float[,] raised = (float[,])original.Clone();
            for (int z = 0; z <= z1 - z0; z++)
                for (int x = 0; x <= x1 - x0; x++)
                {
                    float oldHeight = position.y + size.y * original[z, x];
                    float target = EmbankmentHeight(position.x + (x0 + x) * dx, position.z + (z0 + z) * dz, oldHeight);
                    if (target > oldHeight)
                        raised[z, x] = Mathf.Clamp01((target - position.y) / size.y);
                }

            patches.Add(data, new HeightPatch { x = x0, z = z0, original = original, raised = raised });
            data.SetHeights(x0, z0, raised);
        }

        internal static float EmbankmentHeight(float x, float z, float terrain)
        {
            var offset = new Vector2(x - Joint.x, z - Joint.z);
            float along = Vector2.Dot(offset, Along);
            float across = Vector2.Dot(offset, Across);
            float atBridge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3.2f, -.35f, along));
            float atBank = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(26f, 36f, along));
            // The diverging track opens onto the positive side of the approach.
            float shoulder = across > 0f ? 3.45f + Mathf.Clamp((along - 11f) * .13f, 0f, 2.3f) : 3.45f;
            float beyondShoulder = Mathf.Max(0f, Mathf.Abs(across) - shoulder);
            float slope = .72f * beyondShoulder;
            float toe = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(14.5f, 19f, Mathf.Abs(across)));
            float grade = 156.06f - Mathf.Max(0f, along - 24f) * .024f;
            return Mathf.Lerp(terrain, Mathf.Max(terrain, grade - slope), atBridge * atBank * toe);
        }

        public void Restore()
        {
            foreach (var pair in patches)
            {
                TerrainData data = pair.Key;
                if (data == null)
                    continue;
                HeightPatch patch = pair.Value;
                float[,] current = data.GetHeights(patch.x, patch.z, patch.original.GetLength(1), patch.original.GetLength(0));
                for (int z = 0; z < current.GetLength(0); z++)
                    for (int x = 0; x < current.GetLength(1); x++)
                        if (Mathf.Abs(current[z, x] - patch.raised[z, x]) < .00004f)
                            current[z, x] = patch.original[z, x];
                data.SetHeights(patch.x, patch.z, current);
            }
            patches.Clear();
        }
    }
}
