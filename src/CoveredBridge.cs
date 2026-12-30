using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed partial class DraftTrestle
    {
        private const float CoveredClearHeight = 8f;
        private const float CoveredEave = 9.00f;
        private const float CoveredRidge = 10.02f;
        private const float CoveredVentSill = 7.72f;
        private const float CoveredPortalSetback = .40f;
        private DraftMesh coveredFrame;
        private DraftMesh coveredSiding;
        private DraftMesh coveredRoof;
        private DraftMesh coveredRoofCollision;
        private DraftMesh coveredStone;

        private void BuildCoveredBridge(BridgeSite site, SurveyLine line, List<float> stations, bool distant)
        {
            coveredFrame = new DraftMesh(tileSize: 2.75f);
            coveredSiding = new DraftMesh(tileSize: 2.75f);
            coveredRoof = new DraftMesh(tileSize: 2.25f);
            if (!distant)
                coveredRoofCollision = new DraftMesh();
            coveredStone = new DraftMesh();

            int last = stations.Count - 1;
            int coverEnd = site.walkwayEndTrim > 0f
                ? stations.FindLastIndex(s => s <= line.Length - site.walkwayEndTrim) : last;
            int[] bearings = PlanSpanBearings(site, stations, coverEnd);
            float[] ends = bearings.Select(i => i == 0 ? 0f : i == last ? line.Length : stations[i]).ToArray();
            float halfWidth = 3.25f;
            for (int i = 0; i < bearings.Length - 1 && bearings[i] < coverEnd; i++)
                halfWidth = Mathf.Max(halfWidth, 3.25f + SpanCurveOffset(line, ends[i], ends[i + 1]));

            float end = coverEnd == last ? line.Length : stations[coverEnd];
            for (int i = 0; i < bearings.Length - 1; i++)
            {
                if (bearings[i] >= coverEnd)
                    AddSteelSpan(site, line, ends[i], ends[i + 1], StandardGirderDepth, distant);
                else
                    AddCoveredLattice(line, Mathf.Max(ends[i], CoveredPortalSetback),
                        Mathf.Min(ends[i + 1], end - CoveredPortalSetback), halfWidth, site.deckOffset - .20f);
            }

            AddCoveredShell(site, line, end, halfWidth, distant);
            AddCoveredPortal(line, 0f, halfWidth, site.deckOffset, -1);
            AddCoveredPortal(line, end, halfWidth, site.deckOffset, 1);
            for (int i = 0; i < bearings.Length; i++)
            {
                int index = bearings[i];
                Vector3 right;
                Vector3 track = line.At(ends[i], out right) - Origin;
                if (index <= coverEnd)
                {
                    float seat = track.y + site.deckOffset - .55f;
                    float ground = Mathf.Min(seat - .90f, AbutmentGround(site, index) - .42f);
                    coveredStone.TaperedMasonryPier(track, right, ground, seat - .34f, 2.12f);
                    coveredStone.ConcreteStrip(track - right * (halfWidth + .32f) + Vector3.up * (seat - track.y - .17f),
                        Vector3.Cross(Vector3.up, right), track + right * (halfWidth + .32f) + Vector3.up * (seat - track.y - .17f),
                        Vector3.Cross(Vector3.up, right), 1.56f, .34f, 0f, 2f * (halfWidth + .32f), true, true);
                }
                else if (index == last)
                    AddSteelAbutment(site, track + Vector3.up * (site.deckOffset - GirderTopOffset), right, index, true);
                else
                    AddSteelBent(site, track + Vector3.up * (site.deckOffset - GirderTopOffset), right, index, StandardGirderDepth, distant);
            }
        }

        private Vector3 CoveredPoint(SurveyLine line, float station, float offset, float height)
        {
            Vector3 right;
            return line.At(station, out right) - Origin + right * offset + Vector3.up * height;
        }

        private void AddCoveredShell(BridgeSite site, SurveyLine line, float end, float halfWidth, bool distant)
        {
            float deck = site.deckOffset - .13f;
            float sidingBottom = deck - .29f;
            float eaveOffset = halfWidth + .70f;
            var cuts = new SortedSet<float>(line.Stations.Where(s => s > 0f && s < end)) { 0f, end };
            int bays = Mathf.Max(1, Mathf.CeilToInt(end / (distant ? 4.0f : 2.45f)));
            for (int i = 1; i < bays; i++)
                cuts.Add(end * ((float)i / bays));
            float[] rows = cuts.ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                float a = rows[i];
                Vector3 right;
                Vector3 track = line.At(a, out right) - Origin;
                // Keep the first and last framing behind the painted portal boards.
                if (i == 0)
                    AddCoveredCrossFrame(line, CoveredPortalSetback, halfWidth, deck);
                else if (i == rows.Length - 1)
                    AddCoveredCrossFrame(line, end - CoveredPortalSetback, halfWidth, deck);
                else if (a > CoveredPortalSetback + .08f && a < end - CoveredPortalSetback - .08f)
                    AddCoveredCrossFrame(line, a, halfWidth, deck);
                Vector3 ridge = track + Vector3.up * CoveredRidge;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 rafterEnd = track + right * (side * eaveOffset) + Vector3.up * CoveredEave;
                    if (!distant)
                        coveredRoof.Beam(rafterEnd + Vector3.up * .022f, ridge + Vector3.up * .022f, Vector3.up, .05f, .035f);
                }
                if (i == rows.Length - 1)
                    continue;
                float b = rows[i + 1];
                Vector3 nextRight;
                Vector3 next = line.At(b, out nextRight) - Origin;
                coveredFrame.LengthwiseWalkwayStrip(track + Vector3.up * (deck - .07f), right,
                    next + Vector3.up * (deck - .07f), nextRight, 2f * halfWidth, .14f, a, b, i == 0, i == rows.Length - 2);
                if (!distant)
                    walkwayCollision.CollisionStrip(track + Vector3.up * (deck - .07f), right,
                        next + Vector3.up * (deck - .07f), nextRight, 2f * halfWidth, .14f);

                for (int side = -1; side <= 1; side += 2)
                {
                    float face = side * (halfWidth + .09f);
                    AddCoveredSiding(line, a, b, face, sidingBottom, CoveredVentSill, distant);
                    coveredSiding.Beam(CoveredPoint(line, a, face, 1.12f), CoveredPoint(line, b, face, 1.12f),
                        Vector3.up, .145f, .15f);
                    coveredSiding.Beam(CoveredPoint(line, a, face, CoveredVentSill), CoveredPoint(line, b, face, CoveredVentSill),
                        Vector3.up, .18f, .21f);
                    float eave = side * eaveOffset;
                    float pitchLength = Mathf.Sqrt(eaveOffset * eaveOffset + (CoveredRidge - CoveredEave) * (CoveredRidge - CoveredEave));
                    Vector3 eaveStart = track + right * eave + Vector3.up * CoveredEave;
                    Vector3 eaveEnd = next + nextRight * eave + Vector3.up * CoveredEave;
                    Vector3 ridgeEnd = next + Vector3.up * CoveredRidge;
                    coveredRoof.DoubleSidedPanel(eaveStart, eaveEnd, ridgeEnd, ridge,
                        new Vector2(a / 2.25f, 0f), new Vector2(b / 2.25f, 0f),
                        new Vector2(b / 2.25f, pitchLength / 2.25f), new Vector2(a / 2.25f, pitchLength / 2.25f));
                    if (coveredRoofCollision != null)
                        coveredRoofCollision.UpwardCollisionPanel(eaveStart, eaveEnd, ridgeEnd, ridge);
                    coveredRoof.Beam(CoveredPoint(line, a, eave, CoveredEave - .055f), CoveredPoint(line, b, eave, CoveredEave - .055f),
                        Vector3.up, .15f, .15f);
                }
                coveredRoof.Beam(ridge + Vector3.up * .035f, next + Vector3.up * (CoveredRidge + .035f),
                    Vector3.up, .24f, .09f);
            }
        }

        private void AddCoveredCrossFrame(SurveyLine line, float station, float halfWidth, float deck)
        {
            Vector3 right;
            Vector3 track = line.At(station, out right) - Origin;
            Vector3 across = right * halfWidth;
            Vector3 floor = track + Vector3.up * (deck - .20f);
            Vector3 tie = track + Vector3.up * (CoveredClearHeight + .23f);
            coveredFrame.Beam(floor - across, floor + across, Vector3.up, .31f, .43f);
            coveredFrame.Beam(tie - across, tie + across, Vector3.up, .28f, .31f);

            float seatOffset = halfWidth - .11f;
            float seatHeight = Mathf.Lerp(CoveredRidge, CoveredEave, seatOffset / (halfWidth + .70f)) - .11f;
            Vector3 ridge = track + Vector3.up * (CoveredRidge - .12f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 seat = track + right * (side * seatOffset) + Vector3.up * seatHeight;
                coveredFrame.Beam(seat, ridge, Vector3.up, .19f, .16f);
            }
        }

        private void AttachCoveredRoofCollision(Transform parent, List<UnityEngine.Object> assets)
        {
            if (coveredRoofCollision == null || coveredRoofCollision.Faces.Count == 0)
                return;
            var surface = new GameObject("Covered bridge walkable roof");
            surface.transform.SetParent(parent, false);
            int walkable = LayerMask.NameToLayer("Train_Walkable");
            if (walkable >= 0)
                surface.layer = walkable;
            Mesh roofMesh = coveredRoofCollision.Create(surface.name);
            assets.Add(roofMesh);
            surface.AddComponent<MeshCollider>().sharedMesh = roofMesh;
        }

        private void AddCoveredSiding(SurveyLine line, float a, float b, float offset, float bottom, float top, bool distant)
        {
            int boards = distant ? 1 : Mathf.Max(1, Mathf.CeilToInt((b - a) / .40f));
            for (int i = 0; i < boards; i++)
            {
                float start = Mathf.Lerp(a, b, (float)i / boards);
                float end = Mathf.Lerp(a, b, (i + 1f) / boards);
                float u = (i % 5) * .175f;
                float grain = (top - bottom) / 2.75f;
                coveredSiding.DoubleSidedPanel(CoveredPoint(line, start, offset, bottom), CoveredPoint(line, end, offset, bottom),
                    CoveredPoint(line, end, offset, top), CoveredPoint(line, start, offset, top),
                    new Vector2(0f, u), new Vector2(0f, u + (end - start) / 2.75f),
                    new Vector2(grain, u + (end - start) / 2.75f), new Vector2(grain, u));
                if (!distant)
                {
                    Vector3 right;
                    Vector3 post = line.At(start, out right) - Origin + right * offset;
                    coveredSiding.Beam(post + Vector3.up * bottom, post + Vector3.up * top,
                        right, .048f, .040f);
                }
            }
        }

        private void AddCoveredLattice(SurveyLine line, float a, float b, float halfWidth, float sill)
        {
            if (b <= a)
                return;
            const float upperChord = CoveredEave - .27f;
            const float diagonalRun = 6.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                float wall = side * (halfWidth - .13f);
                foreach (float level in new[] { sill, sill - .23f, CoveredVentSill - .15f, upperChord })
                {
                    int divisions = Mathf.Max(1, Mathf.CeilToInt((b - a) / 2.5f));
                    for (int i = 0; i < divisions; i++)
                        coveredFrame.Beam(CoveredPoint(line, Mathf.Lerp(a, b, (float)i / divisions), wall, level),
                            CoveredPoint(line, Mathf.Lerp(a, b, (i + 1f) / divisions), wall, level),
                            Vector3.up, .32f, .27f);
                }

                for (int hand = -1; hand <= 1; hand += 2)
                {
                    float layer = wall + side * (.067f * hand);
                    for (float root = a - diagonalRun + 1.7f; root < b; root += 1.7f)
                    {
                        float from = Mathf.Max(a, root);
                        float to = Mathf.Min(b, root + diagonalRun);
                        int divisions = Mathf.Max(1, Mathf.CeilToInt((to - from) / 2.5f));
                        for (int i = 0; i < divisions; i++)
                        {
                            float first = Mathf.Lerp(from, to, (float)i / divisions);
                            float second = Mathf.Lerp(from, to, (i + 1f) / divisions);
                            float low = hand > 0 ? sill : upperChord;
                            float high = hand > 0 ? upperChord : sill;
                            Vector3 p = CoveredPoint(line, first, layer, Mathf.Lerp(low, high, (first - root) / diagonalRun));
                            Vector3 q = CoveredPoint(line, second, layer, Mathf.Lerp(low, high, (second - root) / diagonalRun));
                            Vector3 right;
                            line.At(first, out right);
                            coveredFrame.Beam(p, q, right, .24f, .115f);
                        }
                    }
                }
            }
        }

        private void AddCoveredPortal(SurveyLine line, float station, float halfWidth, float deckOffset, int face)
        {
            Vector3 right;
            Vector3 track = line.At(station, out right) - Origin;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Vector3 front = track + forward * (face * .06f);
            Vector3 trimFace = front + forward * (face * .055f);
            float outside = halfWidth + .16f;
            float jamb = halfWidth - .42f;
            float knee = Mathf.Max(2.05f, jamb - .76f);
            const float spring = CoveredClearHeight - .97f;
            const float trimLift = .11f;
            float roofPitch = (CoveredRidge - CoveredEave) / (halfWidth + .70f);
            Vector3 header = trimFace + Vector3.up * (CoveredClearHeight + trimLift);
            coveredSiding.Beam(header - right * knee, header + right * knee, Vector3.up, .12f, .22f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 outward = right * side;
                AddCoveredPortalBoards(front, outward, 0f, knee, CoveredClearHeight, CoveredClearHeight,
                    roofPitch, Mathf.CeilToInt(knee / .29f));
                AddCoveredPortalBoards(front, outward, knee, jamb, CoveredClearHeight, spring,
                    roofPitch, Mathf.CeilToInt((jamb - knee) / .29f));
                float sill = deckOffset - .30f;
                AddCoveredPortalBoards(front, outward, jamb, outside, sill, sill, roofPitch, 3);
                Vector3 edge = trimFace + outward * jamb;
                coveredSiding.Beam(edge + Vector3.up * (spring + trimLift),
                    trimFace + outward * knee + Vector3.up * (CoveredClearHeight + trimLift), forward, .24f, .12f);
                coveredRoof.Beam(front + outward * (halfWidth + .70f) + Vector3.up * CoveredEave,
                    front + Vector3.up * CoveredRidge, Vector3.up, .16f, .20f);
            }
        }

        private void AddCoveredPortalBoards(Vector3 front, Vector3 outward, float inner, float outer,
            float innerBottom, float outerBottom, float roofPitch, int boards)
        {
            for (int i = 0; i < boards; i++)
            {
                float fraction = (float)i / boards;
                float nextFraction = (i + 1f) / boards;
                float left = Mathf.Lerp(inner, outer, fraction);
                float right = Mathf.Lerp(inner, outer, nextFraction);
                float lowLeft = Mathf.Lerp(innerBottom, outerBottom, fraction);
                float lowRight = Mathf.Lerp(innerBottom, outerBottom, nextFraction);
                float highLeft = CoveredRidge - .10f - roofPitch * left;
                float highRight = CoveredRidge - .10f - roofPitch * right;
                Vector3 a = front + outward * left;
                Vector3 b = front + outward * right;
                float grain = (i % 5) * .177f + inner * .09f;
                float grainEnd = grain + (right - left) / 2.75f;
                coveredSiding.DoubleSidedPanel(a + Vector3.up * lowLeft, b + Vector3.up * lowRight,
                    b + Vector3.up * highRight, a + Vector3.up * highLeft,
                    new Vector2(lowLeft / 2.75f, grain), new Vector2(lowRight / 2.75f, grainEnd),
                    new Vector2(highRight / 2.75f, grainEnd), new Vector2(highLeft / 2.75f, grain));
            }
        }
    }
}
