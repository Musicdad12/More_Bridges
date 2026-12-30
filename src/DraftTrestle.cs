using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using More_Bridges;
using DV.OriginShift;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed class DraftMesh
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Faces = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly bool textured;
        private readonly bool repeating;
        private readonly float tileSize;
        private readonly bool wholePerimeter;
        private readonly int grainSeed;
        private static readonly int[] BoxSides = { 0, 1, 2, 3, 7, 6, 5, 4, 0, 4, 5, 1,
            1, 5, 6, 2, 2, 6, 7, 3, 3, 7, 4, 0 };

        public DraftMesh(string seed = null, bool repeating = false, float tileSize = 0f, bool wholePerimeter = false)
        {
            this.tileSize = tileSize;
            this.wholePerimeter = wholePerimeter;
            this.repeating = repeating || tileSize > 0f;
            if (seed == null)
                return;
            int hash = 17;
            foreach (char character in seed)
                hash = unchecked(hash * 31 + character);
            textured = true;
            grainSeed = hash;
        }

        private int GrainAt(Vector3 a, Vector3 b)
        {
            unchecked
            {
                uint hash = (uint)grainSeed;
                for (int i = 0; i < 3; i++)
                {
                    hash = (hash ^ (uint)Mathf.RoundToInt(a[i] * 100f)) * 16777619u;
                    hash = (hash ^ (uint)Mathf.RoundToInt(b[i] * 100f)) * 16777619u;
                }
                hash ^= hash >> 16;
                return (int)(hash % 11u);
            }
        }

        public void Beam(Vector3 a, Vector3 b, Vector3 top, float width, float depth,
            int surface = -1, float lengthOffset = 0f, float endDistance = -1f)
        {
            Vector3 forward = (b - a).normalized;
            if ((b - a).sqrMagnitude < 0.0001f)
                return;
            Vector3 right = Vector3.Cross(top, forward).normalized * (width * 0.5f);
            Vector3 up = Vector3.Cross(forward, right).normalized * (depth * 0.5f);
            var corners = new[] { a-right-up, a+right-up, a+right+up, a-right+up,
                                  b-right-up, b+right-up, b+right+up, b-right+up };
            int variant = surface >= 0 ? surface : textured ? GrainAt(a, b) : 0;
            float length = (b - a).magnitude;
            float textureEnd = endDistance < 0f ? lengthOffset + length : endDistance;
            float[] perimeter = repeating ? new[] { 0f, width, width + depth, 2f * width + depth } : null;
            for (int i = 0; i < BoxSides.Length; i += 4)
            {
                int first = Vertices.Count;
                Quad(corners[BoxSides[i + 3]], corners[BoxSides[i + 2]],
                    corners[BoxSides[i + 1]], corners[BoxSides[i]]);
                if (repeating)
                {
                    for (int corner = 3; corner >= 0; corner--)
                    {
                        int index = BoxSides[i + corner];
                        Vector3 p = corners[index] - a;
                        float scale = tileSize > 0f ? tileSize : TimberGrain.RepeatLength;
                        float u = (index < 4 ? lengthOffset : textureEnd) / scale;
                        float around = index % 4 == 0 && i == 20 ? 1f : perimeter[index % 4] / (2f * (width + depth));
                        float acrossScale = tileSize > 0f ? 2f * (width + depth) / tileSize : 1f;
                        if (wholePerimeter)
                            acrossScale = Mathf.Max(1, Mathf.RoundToInt(acrossScale));
                        uv.Add(i < 8
                            ? new Vector2(0.5f + Vector3.Dot(p, right.normalized) / scale,
                                0.5f + Vector3.Dot(p, up.normalized) * acrossScale / (width + depth))
                            : new Vector2(u, around * acrossScale));
                    }
                    continue;
                }
                if (!textured)
                    continue;
                bool end = i < 8;
                Vector3 transverse = i == 8 || i == 16 ? right.normalized : up.normalized;
                float across = i == 8 || i == 16 ? width : depth;
                for (int j = first; j < first + 4; j++)
                {
                    Vector3 p = Vertices[j] - a;
                    float u = end ? 0.5f + Vector3.Dot(p, right.normalized) / width : Vector3.Dot(p, forward) / length;
                    float v = end ? 0.5f + Vector3.Dot(p, up.normalized) / depth :
                        0.5f + Vector3.Dot(p, transverse) / across *
                        Mathf.Clamp(2f * across / length, 0.16f, 1f);
                    uv.Add(TimberGrain.Uv(variant, u, v));
                }
            }
        }

        public void Post(Vector3 bottom, Vector3 top, float bottomRadius, float topRadius)
        {
            const int sides = 12;
            Vector3 axis = (top - bottom).normalized;
            Vector3 reference = Mathf.Abs(axis.z) < 0.9f ? Vector3.forward : Vector3.right;
            Vector3 across = Vector3.Cross(axis, reference).normalized;
            Vector3 forward = Vector3.Cross(axis, across);
            var lower = new Vector3[sides];
            var upper = new Vector3[sides];
            int variant = textured ? GrainAt(bottom, top) : 0;
            float repeats = (top - bottom).magnitude / TimberGrain.RepeatLength;
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                Vector3 offset = across * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
                lower[i] = bottom + offset * bottomRadius;
                upper[i] = top + offset * topRadius;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Quad(lower[i], lower[j], upper[j], upper[i]);
                if (repeating)
                {
                    float v0 = (float)i / sides, v1 = (float)(i + 1) / sides;
                    uv.Add(new Vector2(0, v0));
                    uv.Add(new Vector2(0, v1));
                    uv.Add(new Vector2(repeats, v1));
                    uv.Add(new Vector2(repeats, v0));
                }
                else if (textured)
                {
                    float v0 = (float)i / sides, v1 = (float)(i + 1) / sides;
                    uv.Add(TimberGrain.Uv(variant, 0, v0));
                    uv.Add(TimberGrain.Uv(variant, 0, v1));
                    uv.Add(TimberGrain.Uv(variant, 1, v1));
                    uv.Add(TimberGrain.Uv(variant, 1, v0));
                }
                Triangle(bottom, lower[j], lower[i]);
                if (textured || repeating)
                    AddCapUv(variant, bottom, lower[j], lower[i], across, forward, bottomRadius);
                Triangle(top, upper[i], upper[j]);
                if (textured || repeating)
                    AddCapUv(variant, top, upper[i], upper[j], across, forward, topRadius);
            }
        }

        private void AddCapUv(int variant, Vector3 center, Vector3 a, Vector3 b,
            Vector3 across, Vector3 forward, float radius)
        {
            if (repeating)
            {
                uv.Add(new Vector2(0.5f, 0.5f));
                uv.Add(new Vector2(0.5f + Vector3.Dot(a - center, across) / TimberGrain.RepeatLength,
                    0.5f + Vector3.Dot(a - center, forward) / (2 * radius)));
                uv.Add(new Vector2(0.5f + Vector3.Dot(b - center, across) / TimberGrain.RepeatLength,
                    0.5f + Vector3.Dot(b - center, forward) / (2 * radius)));
                return;
            }
            uv.Add(TimberGrain.Uv(variant, 0.5f, 0.5f));
            uv.Add(TimberGrain.Uv(variant, 0.5f + Vector3.Dot(a - center, across) / (2 * radius),
                0.5f + Vector3.Dot(a - center, forward) / (2 * radius)));
            uv.Add(TimberGrain.Uv(variant, 0.5f + Vector3.Dot(b - center, across) / (2 * radius),
                0.5f + Vector3.Dot(b - center, forward) / (2 * radius)));
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int first = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
            Faces.Add(first); Faces.Add(first + 1); Faces.Add(first + 2);
        }

        public void CollisionStrip(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, float width, float depth)
        {
            Strip(a, rightA, b, rightB, width, depth, false, 0f, 0f, true, true);
        }

        public void WalkwayStrip(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, float width, float depth,
            float startDistance, float endDistance)
        {
            float start = startDistance / TimberGrain.WalkwayRepeatLength;
            float end = endDistance / TimberGrain.WalkwayRepeatLength;
            if (end <= start)
                return;
            for (int tile = Mathf.FloorToInt(start); tile < Mathf.CeilToInt(end); tile++)
            {
                float from = Mathf.Max(start, tile);
                float to = Mathf.Min(end, tile + 1);
                if (to <= from)
                    continue;
                float t0 = (from - start) / (end - start);
                float t1 = (to - start) / (end - start);
                Strip(Vector3.Lerp(a, b, t0), Vector3.Lerp(rightA, rightB, t0),
                    Vector3.Lerp(a, b, t1), Vector3.Lerp(rightA, rightB, t1),
                    width, depth, true, from - tile, to - tile, from == start, to == end);
            }
        }

        private void Strip(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, float width, float depth,
            bool mapWalkway, float startV, float endV, bool capStart, bool capEnd, bool lengthwise = false, float uScale = 1f,
            bool rotateWoodGrain = false)
        {
            Vector3 vertical = Vector3.up * (depth / 2f);
            rightA *= width / 2f;
            rightB *= width / 2f;
            var corners = new[] { a-rightA-vertical, a+rightA-vertical, a+rightA+vertical, a-rightA+vertical,
                                  b-rightB-vertical, b+rightB-vertical, b+rightB+vertical, b-rightB+vertical };
            for (int i = 0; i < BoxSides.Length; i += 4)
            {
                if ((i == 0 && !capStart) || (i == 4 && !capEnd))
                    continue;
                Quad(corners[BoxSides[i + 3]], corners[BoxSides[i + 2]],
                    corners[BoxSides[i + 1]], corners[BoxSides[i]]);
                if (!mapWalkway)
                    continue;
                for (int j = 3; j >= 0; j--)
                {
                    int index = BoxSides[i + j];
                    int crossSection = index % 4;
                    float across = crossSection == 1 || crossSection == 2 ? 1f : 0f;
                    float along = index < 4 ? startV : endV;
                    if (lengthwise)
                    {
                        float height = crossSection >= 2 ? depth / width : 0f;
                        Vector2 mapped = i < 8 ? new Vector2(across * uScale, along + height * uScale) :
                            i == 12 || i == 20 ? new Vector2((across + height) * uScale, along) :
                            new Vector2(across * uScale, along);
                        uv.Add(rotateWoodGrain ? new Vector2(mapped.x, -mapped.y) : mapped);
                        continue;
                    }
                    uv.Add(new Vector2(across, along));
                }
            }
        }

        public void ConcreteStrip(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, float width,
            float depth, float start, float end, bool capStart, bool capEnd)
        {
            const float scale = 2.6f;
            Strip(a, rightA, b, rightB, width, depth, true, start / scale, end / scale,
                capStart, capEnd, true, width / scale);
        }

        public void LengthwiseWalkwayStrip(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, float width,
            float depth, float start, float end, bool capStart, bool capEnd, bool rotateWoodGrain = false)
        {
            Strip(a, rightA, b, rightB, width, depth, true, start / TimberGrain.WalkwayRepeatLength,
                end / TimberGrain.WalkwayRepeatLength, capStart, capEnd, true, rotateWoodGrain: rotateWoodGrain);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
            Faces.Add(first); Faces.Add(first + 1); Faces.Add(first + 2);
            Faces.Add(first); Faces.Add(first + 2); Faces.Add(first + 3);
        }

        public void DoubleSidedPanel(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            Quad(a, b, c, d);
            uv.Add(uvA); uv.Add(uvB); uv.Add(uvC); uv.Add(uvD);
            Quad(d, c, b, a);
            uv.Add(uvD); uv.Add(uvC); uv.Add(uvB); uv.Add(uvA);
        }

        public void UpwardCollisionPanel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            UpwardCollisionTriangle(a, b, c);
            UpwardCollisionTriangle(a, c, d);
        }

        private void UpwardCollisionTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            float facing = Vector3.Cross(b - a, c - a).y;
            if (Mathf.Abs(facing) > .00001f)
                Triangle(a, facing > 0f ? b : c, facing > 0f ? c : b);
        }

        public void RoundedPier(Vector3 center, Vector3 right, float halfWidth, float radius, float baseY, float topY)
        {
            const int arcSteps = 16;
            const float metersPerTile = 3.30f;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            var ring = new Vector3[2 * (arcSteps + 1)];
            for (int side = 0; side < 2; side++)
                for (int i = 0; i <= arcSteps; i++)
                {
                    float angle = (-.5f + side + (float)i / arcSteps) * Mathf.PI;
                    float offset = halfWidth - radius;
                    ring[side * (arcSteps + 1) + i] = right * ((side == 0 ? offset : -offset) + radius * Mathf.Cos(angle)) +
                        forward * (radius * Mathf.Sin(angle));
                }
            var distances = new float[ring.Length + 1];
            for (int i = 0; i < ring.Length; i++)
                distances[i + 1] = distances[i] + Vector3.Distance(ring[i], ring[(i + 1) % ring.Length]);
            float perimeter = distances[ring.Length];
            int repeats = Mathf.Max(1, Mathf.RoundToInt(perimeter / metersPerTile));
            Vector3 bottom = new Vector3(center.x, baseY, center.z);
            Vector3 top = new Vector3(center.x, topY, center.z);
            float vertical = (topY - baseY) / metersPerTile;
            float vBase = baseY / metersPerTile;
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Length];
                float u0 = distances[i] * repeats / perimeter, u1 = distances[i + 1] * repeats / perimeter;
                Quad(bottom + a, top + a, top + b, bottom + b);
                uv.Add(new Vector2(u0, vBase)); uv.Add(new Vector2(u0, vBase + vertical));
                uv.Add(new Vector2(u1, vBase + vertical)); uv.Add(new Vector2(u1, vBase));

                Vector2 uvA = new Vector2(Vector3.Dot(a, right), Vector3.Dot(a, forward)) / metersPerTile;
                Vector2 uvB = new Vector2(Vector3.Dot(b, right), Vector3.Dot(b, forward)) / metersPerTile;
                Triangle(top, top + b, top + a);
                uv.Add(Vector2.zero); uv.Add(uvB); uv.Add(uvA);
                Triangle(bottom, bottom + a, bottom + b);
                uv.Add(Vector2.zero); uv.Add(uvA); uv.Add(uvB);
            }
        }

        public void TaperedMasonryPier(Vector3 center, Vector3 right, float bottom, float top, float halfWidth)
        {
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            float taper = Mathf.Min(1.05f, (top - bottom) * .045f);
            Vector3 lo = new Vector3(center.x, bottom, center.z);
            Vector3 hi = new Vector3(center.x, top, center.z);
            float[] signs = { -1f, 1f, 1f, -1f };
            var foot = new Vector3[4];
            var head = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float x = signs[i], z = signs[(i + 3) % 4];
                foot[i] = lo + right * (x * (halfWidth + taper)) + forward * (z * (.58f + taper));
                head[i] = hi + right * (x * halfWidth) + forward * (z * .58f);
            }
            const float tile = 2.65f;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                float u = Vector3.Distance(foot[i], foot[j]) / tile;
                float v = (top - bottom) / tile;
                Quad(foot[i], head[i], head[j], foot[j]);
                uv.Add(Vector2.zero); uv.Add(new Vector2(0f, v));
                uv.Add(new Vector2(u, v)); uv.Add(new Vector2(u, 0f));
            }
            Quad(head[3], head[2], head[1], head[0]);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
        }

        public Mesh Create(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            if (uv.Count != 0)
                mesh.SetUVs(0, uv);
            mesh.SetTriangles(Faces, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    internal sealed partial class DraftTrestle
    {
        private static readonly float[] CapOffsets = { -1.34f, -0.46f, 0.46f, 1.34f };
        private readonly DraftMesh wood;
        private readonly DraftMesh repeatingWood = new DraftMesh(repeating: true);
        private readonly DraftMesh walkway = new DraftMesh();
        private readonly DraftMesh stone = new DraftMesh();
        private readonly DraftMesh walkwayCollision = new DraftMesh();
        public readonly Vector3 Origin;

        private DraftTrestle(Vector3 origin, string seed) { Origin = origin; wood = new DraftMesh(seed); }

        public static DraftTrestle Build(BridgeSite site, SurveyLine line, bool steel, bool distant,
            bool truss = false, WalkwayMode walkways = WalkwayMode.OneSide, bool concrete = false,
            bool deckTruss = false, bool covered = false)
        {
            List<float> stations = TerrainSurvey.Stations(site, line);
            if (site.footings.Count != stations.Count * 4 || site.footings.Any(foot => !foot.found))
                throw new InvalidOperationException("Complete the footing survey before generating. Move toward missing terrain and survey again.");

            var draft = new DraftTrestle(line.Points[0], site.id);
            if (covered)
            {
                draft.BuildCoveredBridge(site, line, stations, distant);
                return draft;
            }
            if (deckTruss)
            {
                draft.BuildDeckTruss(site, line, stations, distant, walkways);
                return draft;
            }
            if (concrete)
            {
                draft.BuildConcreteViaduct(site, line, stations, distant);
                return draft;
            }
            if (truss)
            {
                draft.BuildThroughTruss(site, line, stations, distant);
                draft.BuildSelectedWalkways(site, line, distant, walkways, true);
                return draft;
            }
            if (steel)
            {
                draft.BuildSteelViaduct(site, line, stations, distant);
                draft.BuildSelectedWalkways(site, line, distant, walkways, true);
                return draft;
            }
            var previousHeads = new Vector3[4];
            var previousBases = new Vector3[4];
            for (int i = 0; i < stations.Count; i++)
            {
                float station = stations[i];
                Vector3 right;
                Vector3 cap = line.At(station, out right) - draft.Origin + Vector3.up * (site.deckOffset - 0.43f);
                Vector3 forward = Vector3.Cross(right, Vector3.up);
                draft.wood.Beam(cap - right * 1.75f, cap + right * 1.75f, Vector3.up, 0.36f, 0.40f);
                var heads = new Vector3[4];
                var bases = new Vector3[4];
                for (int leg = 0; leg < 4; leg++)
                {
                    Footing footing = site.footings[i * 4 + leg];
                    if (footing.leg != leg || Mathf.Abs(station - footing.station) > 0.005f)
                        throw new InvalidOperationException("Bent locations changed. Survey the footings again.");
                    Vector3 ground = footing.ground - draft.Origin;
                    Vector3 head = cap + right * CapOffsets[leg] - Vector3.up * 0.18f;
                    heads[leg] = head;
                    bases[leg] = ground + Vector3.up * 0.25f;
                    if (distant)
                    {
                        if ((leg == 0 || leg == 3) && head.y - bases[leg].y > 0.6f)
                            draft.repeatingWood.Beam(bases[leg], head, forward, 0.38f, 0.38f);
                    }
                    else if (head.y - ground.y > 0.6f)
                    {
                        draft.stone.Beam(ground - Vector3.up * 0.20f, bases[leg], forward, 0.85f, 0.85f);
                        draft.repeatingWood.Post(bases[leg], head, 0.225f, 0.19f);
                    }
                    else if (head.y + 0.25f > ground.y)
                    {
                        draft.stone.Beam(ground - Vector3.up * 0.20f, head + Vector3.up * 0.25f,
                            forward, 0.85f, 0.85f);
                    }
                }
                if (!distant)
                    draft.Brace(heads[0], heads[3], bases[0], bases[3], forward);
                if (i > 0)
                {
                    Crossing opening = site.crossings.Find(c => c.Contains((stations[i - 1] + station) * 0.5f));
                    if (distant)
                    {
                        if (opening == null && heads[0].y > bases[0].y + 1f)
                        {
                            draft.wood.Beam(previousBases[0], heads[0], -right, 0.18f, 0.14f);
                            draft.wood.Beam(previousBases[3], heads[3], right, 0.18f, 0.14f);
                        }
                    }
                    else if (opening == null)
                    {
                        draft.Brace(previousHeads[0], heads[0], previousBases[0], bases[0], -right);
                        draft.Brace(previousHeads[3], heads[3], previousBases[3], bases[3], right);
                    }
                    else
                    {
                        // Carry the opening on deeper stringers, with no low braces or posts in the bay.
                        foreach (int leg in new[] { 0, 3 })
                            draft.wood.Beam(previousHeads[leg] + Vector3.up * 0.19f,
                                heads[leg] + Vector3.up * 0.19f, Vector3.up, 0.42f, 0.65f);
                    }
                }
                previousHeads = heads;
                previousBases = bases;
            }
            draft.BuildDeck(site, line, distant);
            draft.BuildSelectedWalkways(site, line, distant, walkways, false);
            return draft;
        }

        private void Brace(Vector3 aTop, Vector3 bTop, Vector3 aBottom, Vector3 bBottom, Vector3 normal)
        {
            float rise = Mathf.Min(aTop.y - aBottom.y, bTop.y - bBottom.y);
            if (rise < 1.6f)
                return;
            int levels = Mathf.Max(1, Mathf.CeilToInt(rise / 5.2f));
            float height = (rise - 0.5f) / levels;
            for (int i = 0; i < levels; i++)
            {
                float upper = 0.25f + i * height;
                float lower = upper + height;
                Vector3 a = Vector3.Lerp(aTop, aBottom, upper / (aTop.y - aBottom.y)) + normal * 0.245f;
                Vector3 b = Vector3.Lerp(bTop, bBottom, upper / (bTop.y - bBottom.y)) + normal * 0.245f;
                Vector3 c = Vector3.Lerp(aTop, aBottom, lower / (aTop.y - aBottom.y)) + normal * 0.245f;
                Vector3 d = Vector3.Lerp(bTop, bBottom, lower / (bTop.y - bBottom.y)) + normal * 0.245f;
                wood.Beam(a, b, normal, 0.21f, 0.10f);
                wood.Beam(c, b, normal, 0.21f, 0.10f);
                wood.Beam(a + normal * 0.10f, d + normal * 0.10f, normal, 0.21f, 0.10f);
                if (i == levels - 1)
                    wood.Beam(c, d, normal, 0.21f, 0.10f);
            }
        }

        private void BuildDeck(BridgeSite site, SurveyLine line, bool distant)
        {
            int steps = Mathf.CeilToInt(line.Length / (distant ? 5f : 2f));
            for (int i = 0; i < steps; i++)
            {
                Vector3 rightA, rightB;
                float startDistance = line.Length * i / steps;
                float endDistance = line.Length * (i + 1) / steps;
                Vector3 a = line.At(startDistance, out rightA) - Origin + Vector3.up * site.deckOffset;
                Vector3 b = line.At(endDistance, out rightB) - Origin + Vector3.up * site.deckOffset;
                foreach (float lateral in CapOffsets)
                    repeatingWood.Beam(a + lateral * rightA - Vector3.up * 0.18f,
                        b + lateral * rightB - Vector3.up * 0.18f, Vector3.up, 0.31f, 0.36f,
                        lengthOffset: startDistance, endDistance: endDistance);
            }
            if (distant)
                return;
            Vector3 endRight;
            Vector3 end = line.At(line.Length, out endRight) - Origin + Vector3.up * site.deckOffset;
            if (site.hideBallast)
            {
                Vector3 startRight;
                Vector3 start = line.At(0f, out startRight) - Origin + Vector3.up * site.deckOffset;
                wood.Beam(start - startRight * 2f - Vector3.up * 0.35f,
                    start + startRight * 2f - Vector3.up * 0.35f, Vector3.up, 0.22f, 0.70f);
                wood.Beam(end - endRight * 2f - Vector3.up * 0.35f,
                    end + endRight * 2f - Vector3.up * 0.35f, Vector3.up, 0.22f, 0.70f);
            }
        }

        private void BuildWalkway(BridgeSite site, SurveyLine line, bool distant, bool metal = false, bool left = false)
        {
            const float inner = 1.79f;
            const float outer = 2.72f;
            const float postSide = 2.67f;
            const float railSide = 2.75f;
            const float width = outer - inner;
            const float deckSide = (outer + inner) / 2f;
            float walkwayEnd = Mathf.Clamp(line.Length - site.walkwayEndTrim, 0f, line.Length);
            if (walkwayEnd <= 0f)
                return;
            DraftMesh frame = metal ? steel : wood;
            DraftMesh railing = metal ? walkwayRailing : wood;
            float winding = left ? -1f : 1f;
            Vector3 datum = Origin - Vector3.up * (site.deckOffset + 0.03f);
            if (!distant && !metal)
            {
                int planks = Mathf.CeilToInt(line.Length / 0.47f);
                float pitch = line.Length / planks;
                for (int i = 0; i < planks; i++)
                {
                    float startDistance = i * pitch + 0.0045f;
                    float endDistance = Mathf.Min((i + 1) * pitch - 0.0045f, walkwayEnd);
                    if (endDistance <= startDistance)
                        break;
                    Vector3 rightA, rightB;
                    Vector3 a = line.At(startDistance, out rightA) - datum + rightA * deckSide;
                    Vector3 b = line.At(endDistance, out rightB) - datum + rightB * deckSide;
                    if (left)
                    {
                        a -= rightA * (2f * deckSide);
                        b -= rightB * (2f * deckSide);
                    }
                    walkway.WalkwayStrip(a, rightA, b, rightB, width, 0.10f, startDistance, endDistance);
                }
            }

            int sections = Mathf.CeilToInt(line.Length / (distant ? 5f : 2.75f));
            Vector3 previous = Vector3.zero, previousRight = Vector3.zero;
            float previousDistance = 0f;
            for (int i = 0; i <= sections; i++)
            {
                Vector3 right;
                float distance = Mathf.Min(line.Length * i / sections, walkwayEnd);
                Vector3 deck = line.At(distance, out right) - datum;
                if (left)
                    right = -right;
                Vector3 post = deck + right * postSide;
                float postSize = metal ? 0.065f : 0.105f;
                railing.Beam(post - Vector3.up * 0.16f, post + Vector3.up, right, postSize, postSize);
                if (i > 0)
                {
                    Vector3 deckA = previous + previousRight * deckSide;
                    Vector3 deckB = deck + right * deckSide;
                    float railOffset = metal ? postSide : railSide;
                    float railWidth = metal ? 0.052f : 0.075f;
                    float railDepth = metal ? 0.055f : 0.105f;
                    Vector3 railA = previous + previousRight * railOffset;
                    Vector3 railB = deck + right * railOffset;
                    railing.Beam(railA + Vector3.up * 0.95f, railB + Vector3.up * 0.95f, Vector3.up,
                        railWidth, railDepth, TimberGrain.Handrail, previousDistance, distance);
                    if (metal || !distant)
                        railing.Beam(railA + Vector3.up * 0.51f, railB + Vector3.up * 0.51f, Vector3.up,
                            railWidth, railDepth, lengthOffset: previousDistance, endDistance: distance);
                    if (metal)
                    {
                        walkway.LengthwiseWalkwayStrip(deckA, previousRight * winding, deckB, right * winding, width, 0.10f,
                            previousDistance, distance, i == 1, distance >= walkwayEnd);
                    }
                    else if (distant)
                    {
                        walkway.WalkwayStrip(deckA, previousRight * winding, deckB, right * winding, width, 0.10f,
                            previousDistance, distance);
                    }
                    if (!distant)
                    {
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float offset = side * 0.33f;
                            frame.Beam(deckA + previousRight * offset - Vector3.up * (metal ? 0.10f : 0.15f),
                                deckB + right * offset - Vector3.up * (metal ? 0.10f : 0.15f), Vector3.up,
                                metal ? 0.09f : 0.15f, metal ? 0.10f : 0.23f);
                        }
                        if (metal)
                        {
                            Vector3 arm = deck - Vector3.up * 0.12f;
                            frame.Beam(arm + right * GirderOffset, arm + right * outer, Vector3.up, 0.13f, 0.13f);
                            frame.Beam(deck + right * GirderOffset - Vector3.up * 0.84f,
                                arm + right * 2.60f, Vector3.Cross(right, Vector3.up), 0.08f, 0.09f);
                        }
                        else
                        {
                            wood.Beam(deck + right * 1.25f - Vector3.up * 0.73f,
                                deck + right * 2.66f - Vector3.up * 0.11f, Vector3.Cross(right, Vector3.up), 0.14f, 0.14f);
                        }
                        walkwayCollision.CollisionStrip(deckA, previousRight * winding, deckB, right * winding, width, 0.10f);
                        walkwayCollision.CollisionStrip(railA + Vector3.up * 0.50f, previousRight * winding,
                            railB + Vector3.up * 0.50f, right * winding, railWidth, 1.0f);
                    }
                }
                previous = deck;
                previousRight = right;
                previousDistance = distance;
                if (distance >= walkwayEnd)
                    break;
            }
        }

        private void BuildSelectedWalkways(BridgeSite site, SurveyLine line, bool distant, WalkwayMode mode, bool metal)
        {
            if (line.Length < 100f || mode == WalkwayMode.None)
                return;
            BuildWalkway(site, line, distant, metal);
            if (mode == WalkwayMode.BothSides)
                BuildWalkway(site, line, distant, metal, left: true);
        }

        public static void AttachWalkways(BridgeSite site, SurveyLine line, bool distant, WalkwayMode mode,
            GameObject root, List<UnityEngine.Object> assets, TimberGrain timber)
        {
            var draft = new DraftTrestle(line.Points[0], site.id);
            draft.BuildSelectedWalkways(site, line, distant, mode, false);
            draft.Attach(root, assets, timber);
        }

        public void Attach(GameObject root, List<UnityEngine.Object> assets, TimberGrain timber)
        {
            root.transform.position = Origin + OriginShift.currentMove;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            if (shader == null)
                throw new InvalidOperationException("Could not load the preview material shader.");
            AttachPart(root, assets, wood, timber.Material, "Timber");
            AttachPart(root, assets, repeatingWood, timber.RepeatingMaterial, "Poles and stringers");
            if (coveredFrame != null)
            {
                timber.LoadCoveredBridge();
                AttachPart(root, assets, coveredFrame, timber.RepeatingMaterial, "Covered bridge timber framing");
                AttachPart(root, assets, coveredSiding, timber.CoveredSiding, "Red board siding and portal trim");
                AttachPart(root, assets, coveredRoof, timber.CoveredRoof, "Weathered gable roof");
                AttachPart(root, assets, coveredStone, timber.CoveredPier, "Covered bridge fieldstone piers");
                AttachCoveredRoofCollision(root.transform, assets);
            }
            if (concreteDeck != null)
            {
                timber.LoadConcrete();
                AttachPart(root, assets, concreteDeck, timber.Concrete, "Precast concrete deck");
                AttachPart(root, assets, concretePiers, timber.ConcretePier, "Precast concrete piers");
            }
            if (deckTrussFrame != null)
            {
                timber.LoadDeckTruss();
                timber.LoadConcretePier();
                AttachPart(root, assets, deckTrussFrame, timber.DeckTrussBlue, "Blue deck trusses");
                AttachPart(root, assets, deckTrussPiers, timber.DeckTrussStone, "Tapered masonry piers");
                AttachPart(root, assets, deckTrussSupports, timber.ConcretePier, "Deck truss caps, bearings and stair abutments");
                if (deckTrussBoards.Faces.Count != 0)
                {
                    timber.LoadDeckTrussBoards();
                    AttachPart(root, assets, deckTrussBoards, timber.DeckTrussBoards, "Old wood deck truss walkway");
                }
            }
            if (steel.Faces.Count != 0 || steelTrim.Faces.Count != 0)
                AttachSteel(root, assets, timber);
            else
                AttachPart(root, assets, walkway, timber.WalkwayMaterial, "Walkway boards");
            if (walkwayCollision.Faces.Count != 0)
            {
                var collision = new GameObject("Side walkway collision");
                collision.transform.SetParent(root.transform, false);
                Mesh mesh = walkwayCollision.Create(collision.name);
                assets.Add(mesh);
                var collider = collision.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                if (concreteDeck != null || deckTrussFrame != null)
                {
                    var material = new PhysicMaterial(concreteDeck != null ? "defaultMaterial_ROCK" : "defaultMaterial_METAL");
                    assets.Add(material);
                    collider.sharedMaterial = material;
                    if (deckTrussFrame != null)
                        AttachDeckTrussStairCollision(root.transform, material);
                }
            }
            if (stone.Faces.Count != 0)
            {
                var footings = new Material(shader) { color = new Color(0.36f, 0.35f, 0.33f) };
                assets.Add(footings);
                AttachPart(root, assets, stone, footings, "Footings");
            }
        }

        private static void AttachPart(GameObject root, List<UnityEngine.Object> assets,
            DraftMesh part, Material material, string label)
        {
            if (part.Faces.Count == 0)
                return;
            var item = new GameObject(label);
            item.transform.SetParent(root.transform, false);
            Mesh mesh = part.Create(label);
            assets.Add(mesh);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

    }
}

