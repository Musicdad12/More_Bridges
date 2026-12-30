using System;
using System.Collections.Generic;
using System.Linq;
using More_Bridges;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed partial class DraftTrestle
    {
        private DraftMesh deckTrussFrame;
        private DraftMesh deckTrussPiers;
        private DraftMesh deckTrussSupports;
        private DraftMesh deckTrussBoards;
        private readonly List<StairCollisionBox> deckTrussStairCollision = new List<StairCollisionBox>();
        private const float DeckTrussOffset = 1.42f;
        private const float DeckTrussWalkwayWidth = 1.52f;
        private const float DeckTrussWidening = .50f;
        private const float DeckTrussBoardDepth = .12f;
        private const float DeckTrussStairApproach = 5.4f;

        private struct StairCollisionBox
        {
            public Vector3 start;
            public Vector3 end;
            public float width;
        }

        private void BuildDeckTruss(BridgeSite site, SurveyLine line, List<float> stations, bool distant, WalkwayMode walkways)
        {
            deckTrussFrame = new DraftMesh(tileSize: 2.4f);
            deckTrussPiers = new DraftMesh();
            deckTrussSupports = new DraftMesh(tileSize: 2.6f, wholePerimeter: true);
            deckTrussBoards = new DraftMesh();
            int last = stations.Count - 1;
            int[] bearings = PlanSpanBearings(site, stations, last);
            float[] ends = bearings.Select(i => i == 0 ? 0f : i == last ? line.Length : stations[i]).ToArray();
            float[] depths = new float[ends.Length - 1];
            float[] spanWidths = new float[depths.Length];
            for (int i = 0; i < spanWidths.Length; i++)
                spanWidths[i] = DeckTrussOffset + SpanCurveOffset(line, ends[i], ends[i + 1]);
            float walkwayOffset = Mathf.Max(4.08f, 2f * spanWidths.Max() - DeckTrussOffset + .68f) - DeckTrussWidening / 2f;
            Crossing[] crossings = site.crossings.Concat(site.steelCrossings).ToArray();
            for (int i = 0; i < depths.Length; i++)
            {
                float start = ends[i], end = ends[i + 1];
                depths[i] = Mathf.Clamp((end - start) / 7f, .82f, 3.60f);
                foreach (Crossing crossing in crossings)
                {
                    if (!crossing.hasLowerRail || crossing.start >= end || crossing.end <= start)
                        continue;
                    Vector3 unused;
                    float rail = Mathf.Min(line.At(start, out unused).y, line.At(end, out unused).y);
                    for (int j = 0; j < line.Points.Count; j++)
                        if (line.Stations[j] >= crossing.start && line.Stations[j] <= crossing.end)
                            rail = Mathf.Min(rail, line.Points[j].y);
                    float available = rail + site.deckOffset - GirderTopOffset - crossing.lowerRail - crossing.clearance - .45f;
                    if (available < .42f)
                        throw new InvalidOperationException("Insufficient room for a deck truss over the lower track.");
                    depths[i] = Mathf.Min(depths[i], available);
                }
            }
            float[] bearingDepths = new float[bearings.Length];
            for (int i = 0; i < bearings.Length; i++)
                bearingDepths[i] = .54f * Mathf.Min(depths[Mathf.Max(0, i - 1)], depths[Mathf.Min(i, depths.Length - 1)]);
            float rightDistance = 0f, leftDistance = 0f;
            bool addWalkways = line.Length >= 100f && walkways != WalkwayMode.None;
            // Keep the upper landing clear of the protected switch approach.
            float endAbutment = line.Length - site.walkwayEndTrim - (site.preserveTurnout || site.walkwayEndTrim > 0f ? 1.50f : 0f);
            float walkwayStart = DeckTrussStairApproach;
            float walkwayEnd = endAbutment - DeckTrussStairApproach;
            float stairInside = Mathf.Max(2.11f, spanWidths.Max() + .15f);
            for (int i = 0; i < depths.Length; i++)
            {
                float start = ends[i], end = ends[i + 1];
                float from = bearingDepths[i], to = bearingDepths[i + 1];
                AddDeckTrussSpan(site, line, start, end, depths[i], from, to, spanWidths[i], distant);
                float fromWalk = Mathf.Max(start, walkwayStart);
                float toWalk = Mathf.Min(end, walkwayEnd);
                if (!addWalkways || toWalk <= fromWalk)
                    continue;
                AddDeckTrussWalkway(site, line, start, end, fromWalk, toWalk, depths[i], from, to, spanWidths[i],
                    walkwayOffset, 1, distant, ref rightDistance);
                if (walkways == WalkwayMode.BothSides)
                    AddDeckTrussWalkway(site, line, start, end, fromWalk, toWalk, depths[i], from, to, spanWidths[i],
                        walkwayOffset, -1, distant, ref leftDistance);
            }

            if (addWalkways)
            {
                AddDeckTrussApproach(site, line, 0f, walkwayStart, -1, walkwayOffset, stairInside,
                    ends, depths, bearingDepths, crossings, walkways, distant);
                AddDeckTrussApproach(site, line, endAbutment, walkwayEnd, 1, walkwayOffset, stairInside,
                    ends, depths, bearingDepths, crossings, walkways, distant);
            }
            for (int i = 0; i < bearings.Length; i++)
            {
                Vector3 right;
                Vector3 point = line.At(ends[i], out right) - Origin;
                float top = point.y + site.deckOffset - GirderTopOffset;
                float depth = bearingDepths[i];
                float seat = top - depth - .16f;
                float ground = Mathf.Min(seat - .62f, AbutmentGround(site, bearings[i]) - .45f);
                bool end = i == 0 || i == bearings.Length - 1;
                float bearingWidth = Mathf.Max(spanWidths[Mathf.Max(0, i - 1)], spanWidths[Mathf.Min(i, spanWidths.Length - 1)]);
                const float capDepth = .35f;
                float capTop = seat - .05f;
                deckTrussPiers.TaperedMasonryPier(point, right, ground, capTop, bearingWidth + (end ? .52f : .30f));
                var capCenter = new Vector3(point.x, capTop - capDepth / 2f, point.z);
                float capLeft = bearingWidth + .62f, capRight = capLeft;
                if (addWalkways && ends[i] >= walkwayStart && ends[i] <= walkwayEnd)
                {
                    capRight = Mathf.Max(capRight, walkwayOffset + DeckTrussWalkwayWidth / 2f + .10f);
                    if (walkways == WalkwayMode.BothSides)
                        capLeft = capRight;
                }
                deckTrussSupports.Beam(capCenter - right * capLeft, capCenter + right * capRight, Vector3.up, 1.41f, capDepth);
                Vector3 forward = Vector3.Cross(right, Vector3.up);
                for (int supportedSpan = Mathf.Max(0, i - 1); supportedSpan <= Mathf.Min(i, depths.Length - 1); supportedSpan++)
                {
                    float padDepth = top - depth - capTop;
                    Vector3 pad = new Vector3(point.x, capTop + .5f * padDepth, point.z) +
                        forward * (supportedSpan < i ? -.29f : .29f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 center = pad + right * (side * spanWidths[supportedSpan]);
                        deckTrussSupports.Beam(center - right * .22f, center + right * .22f, Vector3.up, .46f, padDepth);
                    }
                }
            }
        }

        private static float DeckTrussDepthAt(float depth, float from, float to, float t)
        {
            float wave = Mathf.Sin(Mathf.PI * t);
            return Mathf.Lerp(Mathf.Lerp(from, to, t), depth, wave * wave);
        }

        private void AddDeckTrussSpan(BridgeSite site, SurveyLine line, float start, float end, float depth,
            float fromDepth, float toDepth, float halfWidth, bool distant)
        {
            Vector3 heading;
            Vector3 offset = -Origin + Vector3.up * (site.deckOffset - GirderTopOffset);
            Vector3 a = line.At(start, out heading) + offset;
            Vector3 b = line.At(end, out heading) + offset;
            Vector3 right = Vector3.Cross(Vector3.up, b - a).normalized;
            int bays = Mathf.Max(2, Mathf.CeilToInt((end - start) / 3.8f));
            float chord = Mathf.Min(.35f, depth * .26f);
            Vector3 centerOffset = Vector3.up * (chord / 2f);
            int steps = bays * 2;
            var bottom = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                bottom[i] = Vector3.Lerp(a, b, t) - Vector3.up * (DeckTrussDepthAt(depth, fromDepth, toDepth, t) - chord / 2f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 lateral = right * (side * halfWidth);
                Vector3 p = a + lateral - centerOffset, q = b + lateral - centerOffset;
                deckTrussFrame.Beam(p, q, Vector3.up, .28f, chord);
                for (int i = 0; i < steps; i++)
                    deckTrussFrame.Beam(bottom[i] + lateral, bottom[i + 1] + lateral, Vector3.up, .28f, chord);
                for (int i = 0; i < bays; i++)
                {
                    float from = (float)i / bays, to = (i + 1f) / bays;
                    Vector3 left = Vector3.Lerp(p, q, from);
                    Vector3 rightNode = Vector3.Lerp(p, q, to);
                    Vector3 foot = bottom[2 * i + 1] + lateral;
                    deckTrussFrame.Beam(left, foot, right, .19f, .23f);
                    deckTrussFrame.Beam(foot, rightNode, right, .19f, .23f);
                    if (!distant)
                        deckTrussFrame.Beam(foot - Vector3.up * .16f + right * (side * .11f),
                            foot + Vector3.up * .16f + right * (side * .11f), right, .39f, .05f);
                }
                Vector3 forward = Vector3.Cross(right, Vector3.up);
                deckTrussFrame.Beam(p, bottom[0] + lateral, forward, .23f, .26f);
                deckTrussFrame.Beam(q, bottom[steps] + lateral, forward, .23f, .26f);
            }
            Vector3 previous = Vector3.zero, previousRight = Vector3.zero;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector3 trackRight;
                Vector3 track = line.At(Mathf.Lerp(start, end, t), out trackRight) + offset + Vector3.up * .08f;
                Vector3 panel = Vector3.Lerp(a, b, t) - centerOffset;
                Vector3 across = right * (halfWidth + .12f);
                steel.Beam(panel - across, panel + across, Vector3.up, .24f, chord);
                if (i % 2 == 1 || i == 0 || i == steps)
                    deckTrussFrame.Beam(bottom[i] - across, bottom[i] + across, Vector3.up, .15f, .16f);
                if (i > 0)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float rail = side * .72f;
                        steel.Beam(previous + previousRight * rail, track + trackRight * rail, Vector3.up, .20f, .16f);
                    }
                previous = track;
                previousRight = trackRight;
            }
        }

        private void AddDeckTrussWalkway(BridgeSite site, SurveyLine line, float start, float end, float fromWalk, float toWalk,
            float depth, float fromDepth, float toDepth, float halfWidth, float lateral, int side, bool distant,
            ref float tileDistance)
        {
            Vector3 unused;
            Vector3 a = line.At(start, out unused) - Origin;
            Vector3 b = line.At(end, out unused) - Origin;
            Vector3 chordRight = Vector3.Cross(Vector3.up, b - a).normalized;
            float railOffset = (DeckTrussWalkwayWidth / 2f - .04f) * side;
            int sections = Mathf.Max(2, Mathf.CeilToInt((toWalk - fromWalk) / (distant ? 2.6f : .85f)));
            Vector3 previous = Vector3.zero, previousRight = Vector3.zero;
            for (int i = 0; i <= sections; i++)
            {
                float station = Mathf.Lerp(fromWalk, toWalk, (float)i / sections);
                float t = (station - start) / (end - start);
                float profile = DeckTrussDepthAt(depth, fromDepth, toDepth, t);
                Vector3 right;
                Vector3 track = line.At(station, out right) - Origin;
                Vector3 deck = track + right * (side * lateral) +
                    Vector3.up * (site.deckOffset - GirderTopOffset - profile - .22f);
                Vector3 rail = deck + right * railOffset;
                walkwayRailing.Beam(rail, rail + Vector3.up * 1.03f, right, .065f, .065f);
                if (i > 0)
                {
                    float nextTileDistance = tileDistance + Vector3.Distance(previous, deck);
                    deckTrussBoards.LengthwiseWalkwayStrip(previous, previousRight, deck, right, DeckTrussWalkwayWidth,
                        DeckTrussBoardDepth, tileDistance, nextTileDistance, i == 1, i == sections, rotateWoodGrain: true);
                    tileDistance = nextTileDistance;
                    Vector3 priorRail = previous + previousRight * railOffset;
                    for (int level = 1; level <= 2; level++)
                    {
                        Vector3 height = Vector3.up * (level * .50f);
                        walkwayRailing.Beam(priorRail + height, rail + height, Vector3.up, .056f, .068f);
                    }
                    if (!distant)
                    {
                        walkwayCollision.CollisionStrip(previous, previousRight, deck, right, DeckTrussWalkwayWidth, DeckTrussBoardDepth);
                        walkwayCollision.CollisionStrip(priorRail + Vector3.up * .53f, previousRight,
                            rail + Vector3.up * .53f, right, .07f, 1.00f);
                        if (i % 3 == 0)
                        {
                            Vector3 tie = Vector3.Lerp(a, b, t) + chordRight * (side * halfWidth) +
                                Vector3.up * (site.deckOffset - GirderTopOffset - profile + .08f);
                            deckTrussFrame.Beam(tie, deck + right * (side * (DeckTrussWalkwayWidth / 2f - .15f)) - Vector3.up * .12f,
                                Vector3.up, .14f, .16f);
                        }
                    }
                }
                previous = deck;
                previousRight = right;
            }
        }

        private void AddDeckTrussApproach(BridgeSite site, SurveyLine line, float abutmentStation, float walkwayStation,
            int approach, float walkwayOffset, float stairInside, float[] ends, float[] depths, float[] bearingDepths,
            Crossing[] crossings, WalkwayMode walkways, bool distant)
        {
            Vector3 approachRight, walkwayRight;
            Vector3 abutment = line.At(abutmentStation, out approachRight) - Origin;
            Vector3 walk = line.At(walkwayStation, out walkwayRight) - Origin;
            int span = Mathf.Clamp(Array.FindLastIndex(ends, station => station <= walkwayStation), 0, depths.Length - 1);
            float t = Mathf.InverseLerp(ends[span], ends[span + 1], walkwayStation);
            float profile = DeckTrussDepthAt(depths[span], bearingDepths[span], bearingDepths[span + 1], t);
            walk.y += site.deckOffset - GirderTopOffset - profile - .22f;
            Vector3 direction = Vector3.Cross(approachRight, Vector3.up) * approach;
            float upperSurface = abutment.y - .15f;
            float wallTop = abutment.y - .23f;
            float wallBase = Mathf.Min(walk.y - .95f, wallTop - 2.90f);
            foreach (Crossing opening in crossings)
                if (opening.hasLowerRail && opening.start <= abutmentStation + 1f && opening.end >= abutmentStation - 1f)
                    wallBase = Mathf.Max(wallBase, opening.lowerRail + opening.clearance - Origin.y);

            Vector3 wall = abutment + direction * .45f;
            float wallOut = walkwayOffset + DeckTrussWalkwayWidth / 2f + .22f;
            Vector3 left = wall - approachRight * (walkways == WalkwayMode.BothSides ? wallOut : walkwayOffset);
            Vector3 right = wall + approachRight * wallOut;
            AddDeckTrussRetainingWall(left, right, wallBase, wallTop);

            AddDeckTrussStair(walk, walkwayRight, abutment, approachRight, direction, upperSurface,
                walkwayOffset, stairInside, 1, distant);
            if (walkways == WalkwayMode.BothSides)
                AddDeckTrussStair(walk, walkwayRight, abutment, approachRight, direction, upperSurface,
                    walkwayOffset, stairInside, -1, distant);
        }

        private void AddDeckTrussStair(Vector3 walk, Vector3 walkwayRight, Vector3 abutment, Vector3 approachRight,
            Vector3 direction, float upperSurface, float walkwayOffset, float stairInside, int side, bool distant)
        {
            const float slabDepth = .34f;
            const float lowerLength = 1.15f;
            const float upperLength = 1.10f;
            const float halfWalk = DeckTrussWalkwayWidth / 2f;
            float stairOutside = walkwayOffset + halfWalk;
            float stairWidth = stairOutside - stairInside;
            float halfStair = stairWidth / 2f;
            float stairOffset = stairInside + halfStair;
            Vector3 outward = walkwayRight * side;
            Vector3 landingIn = walk + outward * stairInside;
            Vector3 landingOut = walk + outward * stairOutside;
            Vector3 landingDirection = Vector3.Cross(walkwayRight, Vector3.up);
            if (Vector3.Dot(landingDirection, direction) < 0f)
                landingDirection = -landingDirection;
            Vector3 lowerEnd = walk + outward * stairOffset + landingDirection * lowerLength;
            Vector3 top = abutment + approachRight * (side * stairOffset);
            top.y = upperSurface - DeckTrussBoardDepth / 2f;
            Vector3 axis = top - lowerEnd;
            axis.y = 0f;
            Vector3 lowerRight = Vector3.Cross(Vector3.up, landingDirection);
            Vector3 upperRight = Vector3.Cross(Vector3.up, direction);
            Vector3 landingRight = Vector3.Cross(Vector3.up, outward);
            Vector3 landingHalf = landingDirection * (lowerLength / 2f);
            AddDeckTrussLanding(landingIn + landingHalf, landingOut + landingHalf, landingRight,
                lowerLength, slabDepth, distant);
            float innerWalk = walkwayOffset - halfWalk;
            if (innerWalk > stairInside + .10f)
                AddDeckTrussStairGuard(landingIn + outward * .04f, walk + outward * innerWalk, landingRight, distant);
            Vector3 outerGuard = landingOut - outward * .04f;
            AddDeckTrussStairGuard(outerGuard, outerGuard + landingDirection * (lowerLength - .04f),
                Vector3.Cross(Vector3.up, landingDirection), distant);
            float rise = top.y - lowerEnd.y;
            float run = axis.magnitude;
            int steps = Mathf.Max(2, Mathf.CeilToInt(rise / .18f));
            for (int i = 0; i < steps; i++)
            {
                float start = (float)i / steps, end = (i + 1f) / steps;
                Vector3 step = Vector3.Lerp(lowerEnd, top, start);
                Vector3 next = step + axis / steps;
                deckTrussBoards.LengthwiseWalkwayStrip(step, Vector3.Lerp(lowerRight, upperRight, start),
                    next, Vector3.Lerp(lowerRight, upperRight, end), stairWidth,
                    DeckTrussBoardDepth, run * start, run * end, true, true, rotateWoodGrain: true);
            }
            if (!distant)
                AddDeckTrussStairRamp(lowerEnd, top, stairWidth);

            const float backingDepth = .94f;
            Vector3 backingOffset = Vector3.down * (backingDepth / 2f + .16f);
            deckTrussSupports.ConcreteStrip(lowerEnd + backingOffset, lowerRight, top + backingOffset, upperRight,
                stairWidth - .10f, backingDepth, 0f, run, true, true);

            Vector3 approachOut = approachRight * side;
            Vector3 upper = top + direction * (upperLength / 2f);
            Vector3 shoulder = upper + approachOut * (1.54f - stairOffset);
            AddDeckTrussLanding(shoulder, upper + approachOut * halfStair, Vector3.Cross(Vector3.up, approachOut),
                upperLength, slabDepth, distant);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                Vector3 railFoot = lowerEnd + lowerRight * (edge * (halfStair - .04f));
                Vector3 railHead = top + upperRight * (edge * (halfStair - .04f));
                deckTrussFrame.Beam(railFoot - Vector3.up * .15f, railHead - Vector3.up * .15f, Vector3.up, .12f, .20f);
                AddDeckTrussStairGuard(railFoot, railHead, (lowerRight + upperRight).normalized, distant);
            }
        }

        private void AddDeckTrussRetainingWall(Vector3 start, Vector3 end, float bottom, float top)
        {
            if (bottom >= top)
                return;
            start.y = end.y = (top + bottom) / 2f;
            deckTrussSupports.Beam(start, end, Vector3.up, .90f, top - bottom);
        }

        private void AddDeckTrussLanding(Vector3 start, Vector3 end, Vector3 right, float width, float depth, bool distant)
        {
            Vector3 offset = Vector3.down * ((depth - DeckTrussBoardDepth) / 2f);
            start += offset;
            end += offset;
            deckTrussSupports.ConcreteStrip(start, right, end, right, width, depth, 0f,
                Vector3.Distance(start, end), true, true);
            if (!distant)
                deckTrussStairCollision.Add(new StairCollisionBox
                {
                    start = start + Vector3.up * (depth / 2f),
                    end = end + Vector3.up * (depth / 2f),
                    width = width
                });
        }

        private void AddDeckTrussStairRamp(Vector3 start, Vector3 end, float width)
        {
            // Overlap both landings to keep the walking surface continuous through each join.
            Vector3 overlap = (end - start).normalized * .11f;
            Vector3 surface = Vector3.up * (DeckTrussBoardDepth / 2f);
            deckTrussStairCollision.Add(new StairCollisionBox
            {
                start = start + surface - overlap,
                end = end + surface + overlap,
                width = width
            });
        }

        private void AttachDeckTrussStairCollision(Transform parent, PhysicMaterial material)
        {
            if (deckTrussStairCollision.Count == 0)
                return;
            var group = new GameObject("Deck Truss stairs and landing collision");
            group.transform.SetParent(parent, false);
            int walkableLayer = LayerMask.NameToLayer("Train_Walkable");
            const float depth = .30f;
            foreach (StairCollisionBox surface in deckTrussStairCollision)
            {
                var item = new GameObject("Stair walking surface");
                item.transform.SetParent(group.transform, false);
                if (walkableLayer >= 0)
                    item.layer = walkableLayer;
                Vector3 along = surface.end - surface.start;
                Quaternion orientation = Quaternion.LookRotation(along, Vector3.up);
                item.transform.localRotation = orientation;
                item.transform.localPosition = (surface.start + surface.end) / 2f - orientation * Vector3.up * (depth / 2f);
                var collider = item.AddComponent<BoxCollider>();
                collider.size = new Vector3(surface.width, depth, along.magnitude);
                collider.sharedMaterial = material;
            }
        }

        private void AddDeckTrussStairGuard(Vector3 start, Vector3 end, Vector3 right, bool distant)
        {
            int bays = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / 1.35f));
            for (int i = 0; i <= bays; i++)
            {
                Vector3 post = Vector3.Lerp(start, end, (float)i / bays);
                walkwayRailing.Beam(post, post + Vector3.up * 1.03f, right, .065f, .065f);
            }
            for (int level = 1; level <= 2; level++)
            {
                Vector3 height = Vector3.up * (level * .50f);
                walkwayRailing.Beam(start + height, end + height, Vector3.up, .056f, .068f);
            }
            if (!distant)
            {
                Vector3 middle = Vector3.up * .53f;
                walkwayCollision.CollisionStrip(start + middle, right, end + middle, right, .07f, 1f);
            }
        }
    }
}
