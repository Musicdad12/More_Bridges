using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed partial class DraftTrestle
    {
        private const float GirderOffset = 1.02f;
        private const float GirderTopOffset = 0.24f;
        private const float StandardGirderDepth = 0.86f;
        private const float CrossingGirderDepth = 1.17f;
        private readonly DraftMesh steel = new DraftMesh(tileSize: 1.5f);
        private readonly DraftMesh steelTrim = new DraftMesh(tileSize: 1.5f);
        private readonly DraftMesh walkwayRailing = new DraftMesh(tileSize: 0.8f);

        private void BuildSteelViaduct(BridgeSite site, SurveyLine line, List<float> stations, bool distant)
        {
            int last = stations.Count - 1;
            var bearings = new SortedSet<int> { 0, last };
            var towers = new List<int>();
            var crossingDepths = new Dictionary<int, float>();
            var depths = new Dictionary<int, float>();
            int previousEnd = 0;
            foreach (Crossing crossing in site.crossings.Concat(site.steelCrossings).OrderBy(c => c.start))
            {
                int west = stations.FindLastIndex(s => s < crossing.start - 0.8f);
                int east = stations.FindIndex(s => s > crossing.end + 0.8f);
                if (west < previousEnd || east <= west)
                    throw new InvalidOperationException("The steel viaduct needs surveyed footings on both sides of each crossing.");
                if (previousEnd == 0)
                {
                    for (int end = west; end > 1; end -= 3)
                        AddTower(end - 1, bearings, towers);
                }
                else
                {
                    for (int start = previousEnd; start + 1 <= west; start += 3)
                        AddTower(start, bearings, towers);
                }
                bearings.Add(west);
                bearings.Add(east);
                float depth = CrossingGirderDepth;
                if (crossing.hasLowerRail)
                {
                    Vector3 unused;
                    float seat = Mathf.Min(line.At(stations[west], out unused).y, line.At(stations[east], out unused).y);
                    float available = seat + site.deckOffset - GirderTopOffset - crossing.lowerRail - crossing.clearance;
                    if (available < 0.22f)
                        throw new InvalidOperationException("Insufficient depth above the marked lower track.");
                    depth = Mathf.Min(depth, available);
                }
                crossingDepths.Add(west, depth);
                depths[west] = Mathf.Max(depth, StandardGirderDepth);
                depths[east] = Mathf.Max(depth, StandardGirderDepth);
                previousEnd = east;
            }
            for (int start = Mathf.Max(1, previousEnd); start + 1 < last; start += 3)
                AddTower(start, bearings, towers);
            var supports = new Dictionary<int, Vector3[]>();
            foreach (int i in bearings)
            {
                Vector3 right;
                float station = i == last ? line.Length : stations[i];
                Vector3 top = line.At(station, out right) - Origin + Vector3.up * (site.deckOffset - GirderTopOffset);
                if (i == 0 || i == last)
                {
                    AddSteelAbutment(site, top, right, i, i == last);
                    continue;
                }
                float depth;
                supports.Add(i, AddSteelBent(site, top, right, i,
                    depths.TryGetValue(i, out depth) ? depth : StandardGirderDepth, distant));
            }
            foreach (int i in towers)
                BraceSteelTower(supports[i], supports[i + 1], distant);

            int previous = 0;
            foreach (int i in bearings.Skip(1))
            {
                float from = previous == 0 ? 0f : stations[previous];
                float to = i == last ? line.Length : stations[i];
                float depth;
                AddSteelSpan(site, line, from, to,
                    crossingDepths.TryGetValue(previous, out depth) ? depth : StandardGirderDepth, distant);
                previous = i;
            }
        }

        private static void AddTower(int first, SortedSet<int> bearings, List<int> towers)
        {
            bearings.Add(first);
            bearings.Add(first + 1);
            towers.Add(first);
        }

        private void AddSteelAbutment(BridgeSite site, Vector3 top, Vector3 right, int index, bool atEnd)
        {
            float seat = top.y - StandardGirderDepth;
            float surveyed = AbutmentGround(site, index);
            // The turnout-side seat runs back into the bank and projects under the last span.
            bool turnoutSeat = atEnd && site.walkwayEndTrim > 0f;
            if (turnoutSeat)
            {
                float stationGap = site.footings[index * 4].station - site.footings[(index - 1) * 4].station;
                surveyed = Mathf.Lerp(surveyed, AbutmentGround(site, index - 1), 2.65f / stationGap);
            }
            float baseHeight = Mathf.Min(seat - (turnoutSeat ? 2.5f : 0.35f), surveyed - 0.25f);
            Vector3 center = new Vector3(top.x, (baseHeight + seat) * 0.5f, top.z);
            if (turnoutSeat)
                center -= Vector3.Cross(right, Vector3.up) * 1.25f;
            stone.Beam(center - right * 1.85f, center + right * 1.85f, Vector3.up,
                turnoutSeat ? 3.5f : 1.25f, seat - baseHeight);
        }

        private float AbutmentGround(BridgeSite site, int index)
        {
            return Mathf.Min(site.footings[index * 4].ground.y, site.footings[index * 4 + 3].ground.y) - Origin.y;
        }

        private Vector3[] AddSteelBent(BridgeSite site, Vector3 top, Vector3 right, int index, float depth, bool distant)
        {
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 cap = top - Vector3.up * (depth + 0.17f);
            steel.Beam(cap - right * 1.55f, cap + right * 1.55f, Vector3.up, 0.48f, 0.34f);
            var frame = new Vector3[4];
            for (int side = 0; side < 2; side++)
            {
                int leg = side * 3;
                Vector3 ground = site.footings[index * 4 + leg].ground - Origin;
                Vector3 head = cap + right * (side == 0 ? -1.30f : 1.30f);
                Vector3 foot = ground + Vector3.up * 0.25f;
                foot.y = Mathf.Min(foot.y, head.y - 0.15f);
                frame[side] = foot;
                frame[side + 2] = head;
                if (foot.y <= ground.y)
                    continue;
                stone.Beam(ground - Vector3.up * 0.18f, foot, forward, 1.1f, 1.1f);
                steel.Beam(foot, head, forward, 0.28f, 0.31f);
                if (!distant)
                {
                    steelTrim.Beam(foot - Vector3.up * 0.04f, foot + Vector3.up * 0.04f, forward, 0.46f, 0.46f);
                    steelTrim.Beam(head + Vector3.up * 0.075f, head + Vector3.up * 0.15f, forward, 0.48f, 0.48f);
                }
                if (depth > StandardGirderDepth)
                {
                    Vector3 bearing = top - Vector3.up * (StandardGirderDepth + 0.025f) +
                        right * (side == 0 ? -GirderOffset : GirderOffset);
                    steel.Beam(bearing - Vector3.up * (depth - StandardGirderDepth - 0.025f), bearing,
                        forward, 0.45f, 0.50f);
                }
            }
            BraceSteelFace(frame[0], frame[1], frame[2], frame[3], forward, distant);
            return frame;
        }

        private void BraceSteelTower(Vector3[] a, Vector3[] b, bool distant)
        {
            Vector3 normal = Vector3.Cross(Vector3.up, b[2] - a[2]).normalized;
            BraceSteelFace(a[0], b[0], a[2], b[2], -normal, distant);
            BraceSteelFace(a[1], b[1], a[3], b[3], normal, distant);
        }

        private void BraceSteelFace(Vector3 footA, Vector3 footB, Vector3 headA, Vector3 headB, Vector3 normal, bool distant)
        {
            float height = Mathf.Min(headA.y - footA.y, headB.y - footB.y);
            if (height < 1f)
                return;
            int panels = Mathf.Max(1, Mathf.CeilToInt(height / (distant ? 7f : 4.4f)));
            for (int i = 0; i < panels; i++)
            {
                float bottom = (float)i / panels;
                float top = (float)(i + 1) / panels;
                Vector3 a = Vector3.Lerp(footA, headA, bottom);
                Vector3 b = Vector3.Lerp(footB, headB, bottom);
                Vector3 c = Vector3.Lerp(footA, headA, top);
                Vector3 d = Vector3.Lerp(footB, headB, top);
                steel.Beam(a, b, normal, 0.16f, 0.14f);
                steel.Beam(a, d, normal, 0.125f, 0.10f);
                steel.Beam(b + normal * 0.075f, c + normal * 0.075f, normal, 0.125f, 0.10f);
            }
        }

        private void AddSteelSpan(BridgeSite site, SurveyLine line, float start, float end, float depth, bool distant)
        {
            Vector3 rightA, rightB;
            Vector3 offset = -Origin + Vector3.up * (site.deckOffset - GirderTopOffset);
            Vector3 a = line.At(start, out rightA) + offset;
            Vector3 b = line.At(end, out rightB) + offset;
            Vector3 chordRight = Vector3.Cross(Vector3.up, b - a).normalized;
            int braces = Mathf.Max(2, Mathf.CeilToInt((end - start) / 2f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 left = a + rightA * (side * GirderOffset);
                Vector3 right = b + rightB * (side * GirderOffset);
                steel.Beam(left - Vector3.up * depth * .5f, right - Vector3.up * depth * .5f, Vector3.up, 0.115f, depth);
                steelTrim.Beam(left - Vector3.up * .045f, right - Vector3.up * .045f, Vector3.up, .33f, .09f);
                steelTrim.Beam(left - Vector3.up * (depth - .045f), right - Vector3.up * (depth - .045f), Vector3.up, .33f, .09f);
                if (distant)
                    continue;
                for (int i = 0; i <= braces; i++)
                {
                    float t = Mathf.Lerp(0.025f, 0.975f, (float)i / braces);
                    Vector3 p = Vector3.Lerp(left, right, t);
                    steelTrim.Beam(p - Vector3.up * (depth - .08f), p - Vector3.up * .08f, chordRight, .095f, .23f);
                    for (int r = 1; r <= 4; r++)
                    {
                        Vector3 rivet = p - Vector3.up * (depth * r / 5f) + chordRight * (side * .12f);
                        steelTrim.Post(rivet, rivet + chordRight * (side * .021f), .027f, .024f);
                    }
                }
            }
            Vector3 previousTrack = Vector3.zero, previousRight = Vector3.zero;
            for (int i = 0; i <= braces; i++)
            {
                Vector3 right;
                float t = (float)i / braces;
                Vector3 track = line.At(Mathf.Lerp(start, end, t), out right) + offset + Vector3.up * .10f;
                Vector3 chord = Vector3.Lerp(a, b, t) - Vector3.up * .07f;
                Vector3 cross = Vector3.Lerp(rightA, rightB, t) * (GirderOffset + .12f);
                // The floor beams connect the main girders below the tie-bearing stringers.
                steel.Beam(chord - cross, chord + cross, Vector3.up, .22f, .20f);
                if (i > 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float lateral = side * 0.72f;
                        steel.Beam(previousTrack + previousRight * lateral, track + right * lateral,
                            Vector3.up, .17f, .16f);
                    }
                }
                previousTrack = track;
                previousRight = right;
            }
        }

        private void AttachSteel(GameObject root, List<UnityEngine.Object> assets, TimberGrain timber)
        {
            timber.LoadViaductMaterials();
            AttachPart(root, assets, steel, timber.DirtyMetal, "Steel towers, girders and walkway supports");
            AttachPart(root, assets, steelTrim, timber.DirtyMetal, "Riveted plates and flanges");
            if (throughTruss != null)
            {
                timber.LoadConcretePier();
                AttachPart(root, assets, throughTruss, timber.PaintedMetal, "Through truss");
                AttachPart(root, assets, trussPiers, timber.ConcretePier, "Rounded concrete piers");
            }
            AttachPart(root, assets, walkwayRailing, timber.PaintedMetal, "Painted steel railing");
            AttachPart(root, assets, walkway, timber.WoodDecking, "Lengthwise walkway decking");
        }
    }
}
