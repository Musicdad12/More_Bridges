using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed partial class DraftTrestle
    {
        private DraftMesh concreteDeck;
        private DraftMesh concretePiers;
        private const float ConcreteDeckWidth = 6.20f;
        private const float ConcreteSlabDepth = .38f;
        private const float ConcreteGirderDepth = 1.02f;

        private void BuildConcreteViaduct(BridgeSite site, SurveyLine line, List<float> stations, bool distant)
        {
            concreteDeck = new DraftMesh(tileSize: 2.6f);
            concretePiers = new DraftMesh(tileSize: 2.6f, wholePerimeter: true);
            int last = stations.Count - 1;
            int[] bearings = PlanSpanBearings(site, stations, last);
            float[] ends = bearings.Select(i => i == 0 ? 0f : i == last ? line.Length : stations[i]).ToArray();
            var depths = new float[ends.Length - 1];
            for (int i = 0; i < depths.Length; i++)
            {
                float start = ends[i], end = ends[i + 1];
                depths[i] = ConcreteGirderDepth;
                foreach (Crossing crossing in site.crossings.Concat(site.steelCrossings))
                {
                    if (!crossing.hasLowerRail || crossing.start >= end || crossing.end <= start)
                        continue;
                    Vector3 unused;
                    float rail = Mathf.Min(line.At(start, out unused).y, line.At(end, out unused).y);
                    for (int j = 0; j < line.Points.Count; j++)
                        if (line.Stations[j] >= crossing.start && line.Stations[j] <= crossing.end)
                            rail = Mathf.Min(rail, line.Points[j].y);
                    float available = rail + site.deckOffset - .34f - ConcreteSlabDepth -
                        crossing.lowerRail - crossing.clearance - .06f;
                    if (available < .20f)
                        throw new InvalidOperationException("Insufficient clearance for a concrete girder above the lower track.");
                    depths[i] = Mathf.Min(depths[i], available);
                }
                AddPrecastGirders(site, line, start, end, depths[i]);
            }
            for (int i = 0; i < ends.Length; i++)
                AddConcreteBearing(site, line, ends[i], bearings[i],
                    Mathf.Max(depths[Mathf.Max(i - 1, 0)], depths[Mathf.Min(i, depths.Length - 1)]),
                    i == 0 || i == ends.Length - 1);

            float fasciaDepth = ConcreteSlabDepth + Mathf.Min(.82f, depths.Min());
            AddConcreteDeck(site, line, line.Length, distant, builtInWalkways: false, fasciaDepth: fasciaDepth);
            // Keep the deck under the ballast through the turnout, with the raised edges ending before the switch.
            AddConcreteDeck(site, line, line.Length - site.walkwayEndTrim, distant, builtInWalkways: true);
        }

        private void AddPrecastGirders(BridgeSite site, SurveyLine line, float start, float end, float depth)
        {
            Vector3 unused;
            Vector3 a = line.At(start + .035f, out unused) - Origin;
            Vector3 b = line.At(end - .035f, out unused) - Origin;
            Vector3 right = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 soffit = Vector3.up * (site.deckOffset - .34f - ConcreteSlabDepth);
            float flange = Mathf.Min(.18f, depth * .25f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 offset = right * (side * 1.12f) + soffit;
                concreteDeck.Beam(a + offset - Vector3.up * (.5f * depth),
                    b + offset - Vector3.up * (.5f * depth), Vector3.up, .44f, depth);
                concreteDeck.Beam(a + offset - Vector3.up * (.5f * flange),
                    b + offset - Vector3.up * (.5f * flange), Vector3.up, .90f, flange);
                concreteDeck.Beam(a + offset - Vector3.up * (depth - .5f * flange),
                    b + offset - Vector3.up * (depth - .5f * flange), Vector3.up, .72f, flange);
            }
        }

        private void AddConcreteBearing(BridgeSite site, SurveyLine line, float station, int index, float depth, bool end)
        {
            Vector3 right;
            Vector3 rail = line.At(station, out right) - Origin;
            float seat = rail.y + site.deckOffset - .34f - ConcreteSlabDepth - depth - .12f;
            float baseY = Mathf.Min(seat - .95f, AbutmentGround(site, index) - .45f);
            Vector3 cap = new Vector3(rail.x, seat - .29f, rail.z);
            concretePiers.Beam(cap - right * (end ? 2.7f : 2.05f), cap + right * (end ? 2.7f : 2.05f),
                Vector3.up, end ? 1.55f : 1.9f, .58f);
            float bodyTop = seat - .58f;
            Vector3 baseCenter = new Vector3(rail.x, baseY, rail.z);
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            concretePiers.Beam(baseCenter, baseCenter + Vector3.up * (bodyTop - baseY), forward,
                end ? 4.6f : 1.7f, end ? 1.35f : 1.55f);
            if (!end && bodyTop - baseY > 1.3f)
                concretePiers.Beam(baseCenter, baseCenter + Vector3.up * .50f, forward, 2.65f, 2.35f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pad = new Vector3(rail.x, seat + .06f, rail.z) + right * (side * 1.12f);
                steelTrim.Beam(pad - right * .35f, pad + right * .35f, Vector3.up, .66f, .12f);
            }
        }

        private void AddConcreteDeck(BridgeSite site, SurveyLine line, float end, bool distant, bool builtInWalkways,
            float fasciaDepth = 0f)
        {
            if (end <= 0f)
                return;
            int sections = Mathf.CeilToInt(end / (distant ? 3f : 1.4f));
            Vector3 a = Vector3.zero, rightA = Vector3.zero;
            for (int i = 0; i <= sections; i++)
            {
                float finish = end * i / sections;
                Vector3 rightB;
                Vector3 b = line.At(finish, out rightB) - Origin;
                if (i > 0)
                {
                    float start = end * (i - 1) / sections;
                    bool first = i == 1, last = i == sections;
                    if (!builtInWalkways)
                    {
                        Vector3 slab = Vector3.up * (site.deckOffset - .34f - ConcreteSlabDepth / 2f);
                        concreteDeck.ConcreteStrip(a + slab, rightA, b + slab, rightB, ConcreteDeckWidth,
                            ConcreteSlabDepth, start, finish, first, last);
                        const float fasciaWidth = .32f;
                        const float topInset = .025f;
                        Vector3 fascia = Vector3.up * (site.deckOffset - .34f - (fasciaDepth + topInset) / 2f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float edge = side * ((ConcreteDeckWidth - fasciaWidth) / 2f + .015f);
                            concreteDeck.ConcreteStrip(a + fascia + rightA * edge, rightA,
                                b + fascia + rightB * edge, rightB, fasciaWidth, fasciaDepth - topInset,
                                start, finish, first, last);
                        }
                    }
                    else
                    {
                        Vector3 raised = Vector3.up * (site.deckOffset - .17f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 walkA = a + raised + rightA * (side * 2.57f);
                            Vector3 walkB = b + raised + rightB * (side * 2.57f);
                            Vector3 wallA = a + raised + rightA * (side * 2.98f) + Vector3.up * .40f;
                            Vector3 wallB = b + raised + rightB * (side * 2.98f) + Vector3.up * .40f;
                            concreteDeck.ConcreteStrip(walkA, rightA, walkB, rightB, .98f, .35f, start, finish, first, last);
                            concreteDeck.ConcreteStrip(wallA, rightA, wallB, rightB, .22f, .50f, start, finish, first, last);
                            if (!distant)
                            {
                                walkwayCollision.CollisionStrip(walkA, rightA, walkB, rightB, .98f, .35f);
                                walkwayCollision.CollisionStrip(wallA, rightA, wallB, rightB, .22f, .50f);
                            }
                        }
                    }
                }
                a = b;
                rightA = rightB;
            }
        }
    }
}
