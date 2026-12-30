using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed partial class DraftTrestle
    {
        private const float TrussHeight = 8f;
        private const float CrownDepth = .44f;
        private const float ChordWidth = .38f;
        private DraftMesh throughTruss;
        private DraftMesh trussPiers;

        private void BuildThroughTruss(BridgeSite site, SurveyLine line, List<float> stations, bool distant)
        {
            throughTruss = new DraftMesh(tileSize: 2f);
            trussPiers = new DraftMesh();
            int last = stations.Count - 1;
            int turnout = site.walkwayEndTrim > 0f
                ? stations.FindLastIndex(s => s <= line.Length - site.walkwayEndTrim) : last;
            int[] pierIndices = PlanSpanBearings(site, stations, turnout, 40f);
            float[] ends = pierIndices.Select(i => i == 0 ? 0f : i == last ? line.Length : stations[i]).ToArray();
            var halfWidths = new float[ends.Length - 1];
            for (int span = 0; span < halfWidths.Length; span++)
            {
                float start = ends[span], end = ends[span + 1];
                if (pierIndices[span] >= turnout)
                {
                    AddSteelSpan(site, line, start, end, StandardGirderDepth, distant);
                    continue;
                }
                halfWidths[span] = TrussHalfWidth(line, start, end);
                AddThroughSpan(site, line, start, end, halfWidths[span], distant);
            }

            for (int bearing = 0; bearing < ends.Length; bearing++)
            {
                int index = pierIndices[bearing];
                float halfWidth = Mathf.Max(halfWidths[Mathf.Max(0, bearing - 1)],
                    halfWidths[Mathf.Min(bearing, halfWidths.Length - 1)]);
                if (halfWidth > 0f)
                    AddTrussPier(site, line, ends[bearing], index, halfWidth, bearing == 0 || bearing == ends.Length - 1);
                else
                {
                    Vector3 right;
                    Vector3 top = line.At(ends[bearing], out right) - Origin + Vector3.up * (site.deckOffset - GirderTopOffset);
                    if (index == last)
                        AddSteelAbutment(site, top, right, index, true);
                    else
                        AddSteelBent(site, top, right, index, StandardGirderDepth, distant);
                }
            }
        }

        private static int[] PlanSpanBearings(BridgeSite site, List<float> stations, int sectionEnd, float spanLength = 24f)
        {
            int last = stations.Count - 1;
            var bearings = new SortedSet<int> { 0, last };
            int previous = 0;
            foreach (Crossing crossing in site.crossings.Concat(site.steelCrossings).OrderBy(c => c.start))
            {
                int near = stations.FindLastIndex(s => s < crossing.start - 1.25f);
                int far = stations.FindIndex(s => s > crossing.end + 1.25f);
                if (near < previous || far <= near)
                    throw new InvalidOperationException("No surveyed pier locations outside the lower-track opening.");
                AddSpanBearings(stations, previous, near, bearings, spanLength);
                bearings.Add(near);
                bearings.Add(far);
                previous = far;
            }
            AddSpanBearings(stations, previous, sectionEnd, bearings, spanLength);
            if (sectionEnd < last)
            {
                bearings.Add(sectionEnd);
                AddSpanBearings(stations, sectionEnd, last, bearings, spanLength);
            }
            return bearings.ToArray();
        }

        private static void AddSpanBearings(List<float> stations, int from, int to, SortedSet<int> bearings, float spanLength)
        {
            if (to <= from + 1)
                return;
            int spans = Mathf.Max(1, Mathf.CeilToInt((stations[to] - stations[from]) / spanLength));
            int nearest = from;
            for (int span = 1; span < spans; span++)
            {
                float target = Mathf.Lerp(stations[from], stations[to], (float)span / spans);
                nearest++;
                while (nearest + 1 < to && Mathf.Abs(stations[nearest + 1] - target) < Mathf.Abs(stations[nearest] - target))
                    nearest++;
                if (nearest >= to)
                    break;
                bearings.Add(nearest);
            }
        }

        private static float TrussHalfWidth(SurveyLine line, float start, float end)
        {
            // Keep both walkways inside the chord envelope with room for curve and car swing.
            return 3.10f + SpanCurveOffset(line, start, end) + ChordWidth / 2f;
        }

        private static float SpanCurveOffset(SurveyLine line, float start, float end)
        {
            Vector3 unused;
            Vector3 a = line.At(start, out unused);
            Vector3 b = line.At(end, out unused);
            Vector3 right = Vector3.Cross(Vector3.up, b - a).normalized;
            float curve = 0f;
            for (int i = 0; i < line.Points.Count; i++)
                if (line.Stations[i] >= start && line.Stations[i] <= end)
                    curve = Mathf.Max(curve, Mathf.Abs(Vector3.Dot(line.Points[i] - a, right)));
            return curve;
        }

        private void AddTrussPier(BridgeSite site, SurveyLine line, float station, int index, float halfWidth, bool abutment)
        {
            Vector3 right;
            Vector3 track = line.At(station, out right) - Origin;
            float seat = track.y + site.deckOffset - .66f;
            float bottom = Mathf.Min(seat - .55f, AbutmentGround(site, index) - .5f);
            float capDepth = Mathf.Min(.60f, seat - bottom);
            float length = abutment ? 1.75f : 1.25f;
            trussPiers.RoundedPier(track, right, halfWidth + .45f, (length + .40f) / 2f, seat - capDepth, seat);
            if (seat - capDepth > bottom + .02f)
                trussPiers.RoundedPier(track, right, 1.94f, length / 2f, bottom, seat - capDepth);
        }

        private void AddThroughSpan(BridgeSite site, SurveyLine line, float start, float end, float halfWidth, bool distant)
        {
            Vector3 unused;
            Vector3 a = line.At(start + .08f, out unused) - Origin;
            Vector3 b = line.At(end - .08f, out unused) - Origin;
            Vector3 right = Vector3.Cross(Vector3.up, b - a).normalized;
            Vector3 bottom = Vector3.up * (site.deckOffset - .44f);
            float length = end - start;
            float crownRise = Mathf.Clamp(length * .056f, .65f, 2.75f);
            float railRise = 0f;
            for (int i = 0; i < line.Points.Count; i++)
            {
                float station = line.Stations[i];
                if (station > start && station < end)
                {
                    float grade = Mathf.Lerp(a.y, b.y, (station - start) / length);
                    railRise = Mathf.Max(railRise, line.Points[i].y - Origin.y - grade);
                }
            }

            int panels = Mathf.Clamp(2 * Mathf.CeilToInt(length / 9f), 4, 12);
            var deckNodes = new Vector3[panels + 1];
            var upperNodes = new Vector3[panels + 1];
            for (int i = 0; i <= panels; i++)
            {
                Vector3 node = Vector3.Lerp(a, b, (float)i / panels);
                deckNodes[i] = node + bottom;
                if (i == 0 || i == panels)
                    upperNodes[i] = deckNodes[i];
                else
                {
                    float u = 2f * (i - 1) / (panels - 2) - 1f;
                    float height = TrussHeight + .38f + railRise + crownRise * (1f - u * u);
                    upperNodes[i] = node + Vector3.up * height;
                }
            }

            Vector3 forward = Vector3.Cross(right, Vector3.up);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 lateral = right * (side * halfWidth);
                throughTruss.Beam(deckNodes[0] + lateral, deckNodes[panels] + lateral, Vector3.up, ChordWidth, .44f);
                for (int i = 0; i < panels; i++)
                {
                    bool endPost = i == 0 || i == panels - 1;
                    throughTruss.Beam(upperNodes[i] + lateral, upperNodes[i + 1] + lateral,
                        right, endPost ? .52f : CrownDepth, ChordWidth);
                    if (endPost)
                        continue;
                    bool firstHalf = i < panels / 2;
                    Vector3 high = upperNodes[firstHalf ? i : i + 1] + lateral;
                    Vector3 low = deckNodes[firstHalf ? i + 1 : i] + lateral;
                    throughTruss.Beam(high, low, right, .27f, .25f);
                    if (i == panels / 2 - 1 || i == panels / 2)
                        throughTruss.Beam(upperNodes[firstHalf ? i + 1 : i] + lateral,
                            deckNodes[firstHalf ? i : i + 1] + lateral, right, .13f, .13f);
                }

                for (int i = 1; i < panels; i++)
                {
                    AddThroughLacedPost(deckNodes[i] + lateral, upperNodes[i] + lateral, forward, right, distant);
                    if (!distant)
                    {
                        Vector3 face = lateral + right * (side * .22f);
                        foreach (Vector3 joint in new[] { deckNodes[i], upperNodes[i] })
                            steelTrim.Beam(face + joint - Vector3.up * .21f, face + joint + Vector3.up * .21f,
                                right, .56f, .045f);
                    }
                }
            }

            Vector3 across = right * halfWidth;
            for (int i = 0; i <= panels; i++)
            {
                Vector3 floor = deckNodes[i] + Vector3.up * .12f;
                steel.Beam(floor - across, floor + across, Vector3.up, .32f, .40f);
                if (i == 0 || i == panels)
                    continue;
                Vector3 roof = upperNodes[i];
                throughTruss.Beam(roof - across, roof + across, Vector3.up, .28f, .33f);
                if (i < panels - 1)
                {
                    Vector3 nextRoof = upperNodes[i + 1];
                    throughTruss.Beam(roof - across, nextRoof + across, Vector3.up, .16f, .16f);
                    throughTruss.Beam(roof + across, nextRoof - across, Vector3.up, .16f, .16f);
                }
            }

            // Keep the tie stringers on the surveyed curve inside the straight steel spans.
            int steps = Mathf.CeilToInt((end - start) / 1.5f);
            Vector3 supportOffset = -Origin + Vector3.up * (site.deckOffset - .14f);
            for (int i = 0; i < steps; i++)
            {
                Vector3 rightA, rightB;
                Vector3 trackA = line.At(Mathf.Lerp(start, end, (float)i / steps), out rightA) + supportOffset;
                Vector3 trackB = line.At(Mathf.Lerp(start, end, (float)(i + 1) / steps), out rightB) + supportOffset;
                for (int side = -1; side <= 1; side += 2)
                    steel.Beam(trackA + rightA * (side * .72f), trackB + rightB * (side * .72f),
                        Vector3.up, .20f, .16f);
            }
        }

        private void AddThroughLacedPost(Vector3 bottom, Vector3 top, Vector3 forward, Vector3 right, bool distant)
        {
            if (distant)
            {
                throughTruss.Beam(bottom, top, right, .32f, .24f);
                return;
            }

            Vector3 flange = forward * .17f;
            throughTruss.Beam(bottom - flange, top - flange, right, .14f, .22f);
            throughTruss.Beam(bottom + flange, top + flange, right, .14f, .22f);
            int bays = Mathf.CeilToInt(Vector3.Distance(bottom, top) / .95f);
            for (int i = 0; i < bays; i++)
            {
                Vector3 low = Vector3.Lerp(bottom, top, (float)i / bays);
                Vector3 high = Vector3.Lerp(bottom, top, (i + 1f) / bays);
                throughTruss.Beam(low - flange, high + flange, right, .065f, .065f);
                throughTruss.Beam(low + flange, high - flange, right, .065f, .065f);
            }
        }
    }
}
