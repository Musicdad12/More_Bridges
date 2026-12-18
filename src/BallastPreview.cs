using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TrestleWorkshop
{
    public sealed class BallastPreview : MonoBehaviour
    {
        private sealed class Mask
        {
            public Mesh Source;
            public MeshFilter Filter;
            public Bounds MeshBounds;
            public Transform Parent;
            public Vector3 LocalPosition;
            public Mesh ClippedMesh;
            public bool IsLod;
            public MeshRenderer HiddenRenderer;
            public bool Applied;
        }

        private const float SideDistance = 3.5f;
        private const float HeightDistance = 3f;
        private static readonly Vector3 Bridge04TurnoutBallast = new Vector3(6165.4766f, 156.4994f, 5544.7715f);
        internal static readonly FieldInfo ActiveChunks = typeof(RailwayMeshGenerator)
            .GetField("activeChunks", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Dictionary<MeshRenderer, Mask> masks = new Dictionary<MeshRenderer, Mask>();
        private readonly Dictionary<MeshRenderer, Mask> examined = new Dictionary<MeshRenderer, Mask>();
        private readonly HashSet<MeshRenderer> staticBallast = new HashSet<MeshRenderer>();
        private readonly HashSet<MeshRenderer> pooledBallast = new HashSet<MeshRenderer>();
        private RailwayMeshGenerator railway;
        private Vector3[] centerline;
        private string siteName;
        private Bounds deckBounds;
        private Vector3? turnoutBallast;
        private Action ready;
        private readonly List<MeshRenderer> prepared = new List<MeshRenderer>();

        private MeshRenderer[] queue;
        private int cursor;
        private float nextRefresh;
        private float parentCheckAt;
        private TrimPass trim;
        private bool reportedError;
        private bool checkedRailwayParent;
        private bool reportedUnreadable;

        public int MaskedCount { get; private set; }
        public int LodMaskedCount { get; private set; }

        public void Initialize(Vector3[] localCenterline, string label, Vector3 origin, Action onReady)
        {
            centerline = localCenterline;
            siteName = label;
            if (label == "Map Bridge 04")
                turnoutBallast = Bridge04TurnoutBallast - origin;
            ready = onReady;
            deckBounds = new Bounds(centerline[0], Vector3.zero);
            foreach (Vector3 point in centerline)
                deckBounds.Encapsulate(point);
            deckBounds.Expand(new Vector3(2f * SideDistance, 2f * HeightDistance, 2f * SideDistance));
            parentCheckAt = Time.realtimeSinceStartup + 0.25f;
        }

        public void AddStaticBallast(IEnumerable<MeshRenderer> renderers)
        {
            staticBallast.RemoveWhere(renderer => renderer == null);
            staticBallast.UnionWith(renderers);
            nextRefresh = 0f;
        }

        private void RefreshLoadedRailChunks()
        {
            if (railway == null || !railway.isActiveAndEnabled)
                railway = FindObjectOfType<RailwayMeshGenerator>();
            var registry = railway == null || ActiveChunks == null ? null :
                ActiveChunks.GetValue(railway) as Dictionary<Vector2Int, List<TrackChunk>>;
            pooledBallast.Clear();
            if (registry != null)
            {
                // Slot zero is the ballast assigned by ScheduleGenerateBaseAndRail.
                foreach (List<TrackChunk> cell in registry.Values)
                    foreach (TrackChunk chunk in cell)
                    {
                        if (chunk == null || chunk.isSleepers || chunk.poolObjects == null || chunk.poolObjects.Length == 0)
                            continue;
                        TrackChunkPoolObject pooled = chunk.poolObjects[0];
                        if (pooled != null && pooled.meshRenderer != null)
                            pooledBallast.Add(pooled.meshRenderer);
                    }
            }

            if (!checkedRailwayParent && railway != null && (registry == null || pooledBallast.Count == 0) &&
                Time.realtimeSinceStartup >= parentCheckAt && railway.parent != null)
            {
                checkedRailwayParent = true;
                foreach (MeshRenderer renderer in railway.parent.GetComponentsInChildren<MeshRenderer>())
                    if (IsPooledBallastMaterial(renderer))
                        staticBallast.Add(renderer);
            }
            // Forget old pooled objects so the lookup stays bounded as the player travels.
            var stale = new List<MeshRenderer>();
            foreach (var item in examined)
                if (!IsCurrent(item.Key, item.Value))
                    stale.Add(item.Key);
            foreach (MeshRenderer renderer in stale)
                examined.Remove(renderer);
            var nearby = new HashSet<MeshRenderer>(pooledBallast);
            nearby.UnionWith(staticBallast);
            nearby.RemoveWhere(renderer => renderer == null || !renderer.enabled ||
                examined.ContainsKey(renderer) || !OverlapsDeckBounds(renderer));
            queue = new MeshRenderer[nearby.Count];
            nearby.CopyTo(queue);
            cursor = 0;
        }

        private bool OverlapsDeckBounds(MeshRenderer renderer)
        {
            if (IsTurnoutBallast(renderer))
                return true;
            Bounds bounds = renderer.bounds;
            bounds.center -= transform.position;
            return deckBounds.Intersects(bounds);
        }

        private bool IsTurnoutBallast(MeshRenderer renderer)
        {
            Transform parent = renderer.transform.parent;
            return turnoutBallast.HasValue && renderer.name == "ballast" &&
                parent != null && parent.name == "Graphical" && parent.parent != null &&
                parent.parent.name == "junc-right" &&
                (renderer.transform.position - transform.position - turnoutBallast.Value).sqrMagnitude < 0.36f;
        }

        private bool IsPooledBallastMaterial(MeshRenderer renderer)
        {
            if (renderer == null || renderer.name != "TrackChunkPoolObject" || railway == null || railway.baseMat == null)
                return false;
            Material material = renderer.sharedMaterial;
            return material != null && (material == railway.baseMat ||
                material.name == railway.baseMat.name ||
                material.name == railway.baseMat.name + " (Instance)");
        }

        public static bool IsStaticBallast(MeshRenderer renderer)
        {
            if (renderer == null || renderer.name == "TrackChunkPoolObject")
                return false;
            if (renderer.name.Equals("ballast", StringComparison.OrdinalIgnoreCase))
                return true;
            foreach (Material material in renderer.sharedMaterials)
                if (IsLodMaterial(material))
                    return true;
            return false;
        }

        private static bool IsLodMaterial(Material material)
        {
            return material != null && material.shader != null &&
                material.shader.name.IndexOf("Ballast LOD", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private List<int> BallastSubmeshes(MeshRenderer renderer, Mesh mesh, bool pooled)
        {
            var submeshes = new List<int>();
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
            {
                Material material = materials[i];
                bool namedBallast = renderer.name.Equals("ballast", StringComparison.OrdinalIgnoreCase) &&
                    material != null && (material.name.IndexOf("ballast", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    material.name.IndexOf("gravel", StringComparison.OrdinalIgnoreCase) >= 0);
                if (mesh.GetTopology(i) == MeshTopology.Triangles &&
                    ((pooled && i == 0) || namedBallast || IsLodMaterial(material)))
                    submeshes.Add(i);
            }
            return submeshes;
        }

        private void LateUpdate()
        {
            if (centerline == null)
                return;
            try
            {
                if (masks.Count != 0)
                    ClearExpired();
                if (queue == null && trim == null && Time.realtimeSinceStartup >= nextRefresh)
                {
                    nextRefresh = Time.realtimeSinceStartup + 0.5f;
                    RefreshLoadedRailChunks();
                }
                if (queue != null)
                    ProcessBatch();
                if (queue == null)
                    CommitPrepared();
            }
            catch (Exception error)
            {
                if (!reportedError)
                    Debug.LogWarning("[More Bridges] Could not trim ballast: " + error.Message);
                reportedError = true;
                Action callback = ready;
                ready = null;
                enabled = false;
                if (callback != null)
                    callback();
            }
        }

        private static bool IsCurrent(MeshRenderer renderer, Mask state)
        {
            return renderer != null && renderer.gameObject.activeInHierarchy && renderer.enabled &&
                renderer.transform.parent == state.Parent && renderer.transform.localPosition == state.LocalPosition &&
                state.Filter != null && state.Filter.sharedMesh ==
                    (state.Applied && state.ClippedMesh != null ? state.ClippedMesh : state.Source) &&
                state.Source != null && state.Source.bounds.Equals(state.MeshBounds);
        }

        private void ClearExpired()
        {
            var expired = new List<MeshRenderer>();
            foreach (KeyValuePair<MeshRenderer, Mask> pair in masks)
            {
                MeshRenderer renderer = pair.Key;
                Mask mask = pair.Value;
                if (!IsCurrent(renderer, mask))
                    expired.Add(renderer);
            }

            foreach (MeshRenderer renderer in expired)
            {
                Mask mask = masks[renderer];
                if (mask.Applied)
                {
                    MaskedCount--;
                    if (mask.IsLod)
                        LodMaskedCount--;
                }
                Restore(mask);
                masks.Remove(renderer);
                examined.Remove(renderer);
            }

        }

        private void ProcessBatch()
        {
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            int scanned = 0;
            while ((trim != null || cursor < queue.Length) && scanned < 128)
            {
                if (trim != null)
                {
                    if (IsCurrent(trim.Renderer, trim.State))
                    {
                        trim.Step(began);
                        if (trim.Pending)
                            return;
                        Prepare(trim);
                        examined[trim.Renderer] = trim.State;
                    }
                    trim = null;
                    if (BudgetSpent(began))
                        break;
                    continue;
                }
                if (scanned++ > 0 && BudgetSpent(began))
                    break;
                MeshRenderer renderer = queue[cursor++];
                if (renderer == null || !renderer.enabled || renderer.forceRenderingOff || masks.ContainsKey(renderer))
                    continue;

                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;

                Mesh mesh = filter.sharedMesh;
                bool pooled = pooledBallast.Contains(renderer) || IsPooledBallastMaterial(renderer);
                var state = new Mask { Source = mesh, Filter = filter, MeshBounds = mesh.bounds, Parent = renderer.transform.parent,
                    LocalPosition = renderer.transform.localPosition, IsLod = !pooled };
                if (IsTurnoutBallast(renderer))
                {
                    state.IsLod = false;
                    HideBallast(renderer, state);
                    continue;
                }
                Bounds bounds = renderer.bounds;
                bounds.center -= transform.position;
                List<int> nearby = FindSegments(bounds, centerline);
                if (nearby.Count == 0)
                {
                    examined[renderer] = state;
                    continue;
                }
                List<int> submeshes = BallastSubmeshes(renderer, mesh, pooled);
                if (submeshes.Count == 0)
                {
                    examined[renderer] = state;
                    continue;
                }
                if (mesh.subMeshCount == 1 && renderer.sharedMaterials.Length == 1 &&
                    (pooled || (mesh.name == "ballast" && renderer.name == "ballast")) &&
                    FitsDeck(bounds, nearby))
                {
                    HideBallast(renderer, state);
                    continue;
                }
                if (!mesh.isReadable)
                {
                    examined[renderer] = state;
                    if (!reportedUnreadable)
                    {
                        reportedUnreadable = true;
                        Debug.LogWarning("[More Bridges] " + siteName + " has an unreadable ballast mesh (" + renderer.name + " / " + mesh.name + ").");
                    }
                    continue;
                }
                trim = new TrimPass(renderer, state, centerline, nearby, submeshes, transform.worldToLocalMatrix);
            }
            if (cursor >= queue.Length && trim == null)
                queue = null;
        }

        private void HideBallast(MeshRenderer renderer, Mask state)
        {
            examined[renderer] = state;
            state.HiddenRenderer = renderer;
            masks.Add(renderer, state);
            prepared.Add(renderer);
        }

        private bool FitsDeck(Bounds bounds, List<int> segments)
        {
            // A shared or partly overlapping ballast mesh must be clipped, never hidden wholesale.
            Vector3 middle = bounds.center;
            middle.y = bounds.max.y;
            if (!IsOverDeck(middle, centerline, segments))
                return false;
            var start = new BallastEnd(centerline[0], centerline[1]);
            var end = new BallastEnd(centerline[centerline.Length - 1], centerline[centerline.Length - 2]);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = middle + new Vector3(x * bounds.extents.x, 0f, z * bounds.extents.z);
                    if (start.DistanceIntoBridge(corner) < 0.25f || end.DistanceIntoBridge(corner) < 0.25f ||
                        !IsOverDeck(corner, centerline, segments))
                        return false;
                }
            return true;
        }

        private static bool BudgetSpent(long began)
        {
            return System.Diagnostics.Stopwatch.GetTimestamp() - began >
                System.Diagnostics.Stopwatch.Frequency * 0.003;
        }

        private static List<int> FindSegments(Bounds bounds, Vector3[] points)
        {
            var segments = new List<int>();
            bounds.Expand(new Vector3(SideDistance * 2f, HeightDistance * 2f, SideDistance * 2f));
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                if (Mathf.Min(a.x, b.x) <= max.x && Mathf.Max(a.x, b.x) >= min.x &&
                    Mathf.Min(a.y, b.y) <= max.y && Mathf.Max(a.y, b.y) >= min.y &&
                    Mathf.Min(a.z, b.z) <= max.z && Mathf.Max(a.z, b.z) >= min.z)
                    segments.Add(i);
            }
            return segments;
        }

        private sealed class TrimPass
        {
            public readonly MeshRenderer Renderer;
            public readonly Mask State;
            public readonly Dictionary<int, List<int>> ChangedSubmeshes = new Dictionary<int, List<int>>();
            public BallastVertexBuffer Buffer;
            public bool Pending { get { return submeshIndex < submeshes.Count; } }
            private int[] original;
            private List<int> keep;
            private bool changed;
            private readonly List<int> submeshes;
            private int submeshIndex;
            private readonly Vector3[] vertices;
            private readonly Vector3[] points;
            private readonly List<int> segments;
            private readonly Matrix4x4 toSurvey;
            private readonly BallastEnd start, end;
            private readonly int[] triangle = new int[3], clipped = new int[4];
            private readonly Vector3[] surveyVertices = new Vector3[3];
            private readonly float[] startDistances = new float[3], endDistances = new float[3];
            private int cursor;

            public TrimPass(MeshRenderer renderer, Mask state, Vector3[] points, List<int> nearby, List<int> submeshes,
                Matrix4x4 worldToSurvey)
            {
                Renderer = renderer;
                State = state;
                this.points = points;
                this.submeshes = submeshes;
                segments = nearby;
                start = new BallastEnd(points[0], points[1]);
                end = new BallastEnd(points[points.Length - 1], points[points.Length - 2]);
                vertices = state.Source.vertices;
                toSurvey = worldToSurvey * renderer.localToWorldMatrix;
            }

            public void Step(long began)
            {
                int processed = 0;
                while (Pending)
                {
                    if (original == null)
                    {
                        original = State.Source.GetTriangles(submeshes[submeshIndex]);
                        keep = new List<int>(original.Length);
                        changed = false;
                        cursor = 0;
                    }
                    if (cursor == original.Length)
                    {
                        if (changed)
                            ChangedSubmeshes.Add(submeshes[submeshIndex], keep);
                        original = null;
                        submeshIndex++;
                        continue;
                    }
                    if (processed++ == 32)
                    {
                        if (BudgetSpent(began))
                            return;
                        processed = 0;
                    }
                    ProcessTriangle(cursor);
                    cursor += 3;
                }
            }

            private void ProcessTriangle(int i)
            {
                Vector3 midpoint = (vertices[original[i]] + vertices[original[i + 1]] + vertices[original[i + 2]]) / 3f;
                Vector3 worldMidpoint = toSurvey.MultiplyPoint3x4(midpoint);
                bool nearStart = start.IsNear(worldMidpoint);
                bool nearEnd = end.IsNear(worldMidpoint);
                if (State.IsLod || nearStart || nearEnd)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        triangle[j] = original[i + j];
                        surveyVertices[j] = toSurvey.MultiplyPoint3x4(vertices[triangle[j]]);
                        startDistances[j] = start.DistanceIntoBridge(surveyVertices[j]);
                        endDistances[j] = end.DistanceIntoBridge(surveyVertices[j]);
                    }
                    // Distance meshes can have a triangle longer than the bridge.
                    bool cutsStart = nearStart || (State.IsLod && CrossesEnd(start, startDistances));
                    bool cutsEnd = nearEnd || (State.IsLod && CrossesEnd(end, endDistances));
                    if (cutsStart || cutsEnd)
                    {
                        if ((!cutsStart || HasInsideVertex(startDistances)) && (!cutsEnd || HasInsideVertex(endDistances)))
                        {
                            changed = true;
                            if (cutsStart)
                                KeepApproach(startDistances);
                            if (cutsEnd)
                                KeepApproach(endDistances);
                            return;
                        }
                        keep.AddRange(triangle);
                        return;
                    }
                }
                if (IsOverDeck(worldMidpoint, points, segments))
                {
                    changed = true;
                    return;
                }

                keep.Add(original[i]);
                keep.Add(original[i + 1]);
                keep.Add(original[i + 2]);
            }

            private static bool HasInsideVertex(float[] distance)
            {
                return distance[0] > 0f || distance[1] > 0f || distance[2] > 0f;
            }

            private bool CrossesEnd(BallastEnd boundary, float[] distance)
            {
                for (int i = 0; i < 3; i++)
                {
                    int next = (i + 1) % 3;
                    float a = distance[i], b = distance[next];
                    if ((a > 0f) == (b > 0f))
                        continue;
                    Vector3 intersection = Vector3.LerpUnclamped(surveyVertices[i], surveyVertices[next], a / (a - b));
                    if (boundary.IsNear(intersection))
                        return true;
                }
                return false;
            }

            private void KeepApproach(float[] distance)
            {
                if (distance[0] >= 0f && distance[1] >= 0f && distance[2] >= 0f)
                    return;
                if (Buffer == null)
                    Buffer = new BallastVertexBuffer(State.Source);
                int count = BallastEnd.ClipTriangle(triangle, distance, clipped, Buffer);
                for (int j = 1; j + 1 < count; j++)
                {
                    keep.Add(clipped[0]);
                    keep.Add(clipped[j]);
                    keep.Add(clipped[j + 1]);
                }
            }
        }

        private void Prepare(TrimPass pass)
        {
            if (pass.ChangedSubmeshes.Count == 0)
                return;

            MeshRenderer renderer = pass.Renderer;
            Mask mask = pass.State;
            Mesh clipped = Instantiate(mask.Source);
            try
            {
                if (pass.Buffer != null)
                    pass.Buffer.Apply(clipped);
                if (clipped.vertexCount > 65535 && clipped.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                    clipped.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                // A change in index format clears all submeshes in Unity.
                if (clipped.indexFormat != mask.Source.indexFormat)
                {
                    clipped.subMeshCount = mask.Source.subMeshCount;
                    for (int i = 0; i < clipped.subMeshCount; i++)
                        if (!pass.ChangedSubmeshes.ContainsKey(i))
                            clipped.SetIndices(mask.Source.GetIndices(i), mask.Source.GetTopology(i), i, false);
                }
                foreach (KeyValuePair<int, List<int>> submesh in pass.ChangedSubmeshes)
                    clipped.SetTriangles(submesh.Value, submesh.Key, false);
                mask.ClippedMesh = clipped;
                masks.Add(renderer, mask);
                prepared.Add(renderer);
            }
            catch
            {
                Destroy(clipped);
                throw;
            }
        }

        private void CommitPrepared()
        {
            foreach (MeshRenderer renderer in prepared)
            {
                Mask mask;
                if (!masks.TryGetValue(renderer, out mask) || !IsCurrent(renderer, mask))
                    continue;
                if (mask.HiddenRenderer != null)
                    mask.HiddenRenderer.forceRenderingOff = true;
                else
                    mask.Filter.sharedMesh = mask.ClippedMesh;
                mask.Applied = true;
                MaskedCount++;
                if (mask.IsLod)
                    LodMaskedCount++;
            }
            prepared.Clear();
            Action callback = ready;
            ready = null;
            if (callback != null)
                callback();
        }

        private static bool IsOverDeck(Vector3 point, Vector3[] points, List<int> segments)
        {
            foreach (int i in segments)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                Vector3 delta = b - a;
                float lengthSquared = delta.x * delta.x + delta.z * delta.z;
                if (lengthSquared < 0.001f)
                    continue;

                float t = ((point.x - a.x) * delta.x + (point.z - a.z) * delta.z) / lengthSquared;
                if ((i == 1 && t < 0f) || (i == points.Length - 1 && t > 1f))
                    continue;

                Vector3 offset = point - (a + Mathf.Clamp01(t) * delta);
                if (Mathf.Abs(offset.y) <= HeightDistance &&
                    offset.x * offset.x + offset.z * offset.z <= SideDistance * SideDistance)
                    return true;
            }
            return false;
        }

        private static void Restore(Mask mask)
        {
            if (mask.Applied && mask.HiddenRenderer != null)
                mask.HiddenRenderer.forceRenderingOff = false;
            if (mask.Applied && mask.Filter != null && mask.Filter.sharedMesh == mask.ClippedMesh)
                mask.Filter.sharedMesh = mask.Source;
            if (mask.ClippedMesh != null)
                Destroy(mask.ClippedMesh);
        }

        private void OnDisable()
        {
            ready = null;
            queue = null;
            trim = null;
            foreach (Mask mask in masks.Values)
                Restore(mask);
            masks.Clear();
            examined.Clear();
            prepared.Clear();
            MaskedCount = 0;
            LodMaskedCount = 0;
        }
    }
}

