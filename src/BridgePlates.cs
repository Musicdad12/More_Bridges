using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DV.OriginShift;
using DV.PointSet;
using UnityEngine;
using UnityModManagerNet;
using Object = UnityEngine.Object;

namespace TrestleWorkshop
{
    internal sealed class BridgePlates : IDisposable
    {
        private sealed class Plate
        {
            public BridgeSite Site;
            public SurveyLine Line;
            public GameObject Model;
            public Material Material;
        }

        private struct Sleeper
        {
            public EquiPointSet.Point Point;
            public float Station;
            public float Error;
            public float VerticalOffset;
        }

        private static readonly FieldInfo SleeperMesh = typeof(RailwayMeshGenerator)
            .GetField("sleeperMesh", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly List<Plate> plates = new List<Plate>();
        private readonly List<Sleeper> candidates = new List<Sleeper>();
        private readonly string modPath;
        private RailwayMeshGenerator railway;
        private GameObject root;
        private Texture2D atlas;
        private Mesh face;
        private float nextScan;
        private bool failed;

        public BridgePlates(IEnumerable<BridgeSite> sites, string modPath)
        {
            this.modPath = modPath;
            foreach (BridgeSite site in sites)
            {
                List<Vector3> path = site.steelPath.Count > 1 ? site.steelPath : site.path;
                if (site.plateIndex >= 0 && site.plateIndex < 128 && path.Count > 1)
                    plates.Add(new Plate { Site = site, Line = new SurveyLine(path) });
            }
        }

        public void Tick()
        {
            if (failed)
                return;
            if (!WorldStreamingInit.IsLoaded)
            {
                foreach (Plate plate in plates)
                    Remove(plate);
                return;
            }
            if (root != null)
                root.transform.position = OriginShift.currentMove;
            if (Time.realtimeSinceStartup < nextScan)
                return;
            nextScan = Time.realtimeSinceStartup + .75f;
            Camera camera = PlayerManager.ActiveCamera;
            Transform viewer = camera != null ? camera.transform : PlayerManager.PlayerTransform;
            if (viewer == null)
                return;
            Vector3 observer = viewer.position - OriginShift.currentMove;
            var doubleTrack = UnityModManager.FindMod("DoubleTrack");
            foreach (Plate plate in plates)
            {
                bool excluded = doubleTrack != null && doubleTrack.Active && MapTest.DoubleTrackExclusions.Contains(plate.Site.name);
                float distance = (observer - plate.Line.Points[0]).sqrMagnitude;
                if (excluded || distance > 90f * 90f)
                    Remove(plate);
                else if (plate.Model == null && distance <= 70f * 70f)
                {
                    try
                    {
                        Add(plate);
                    }
                    catch (Exception error)
                    {
                        Debug.LogWarning("[More Bridges] Could not render the bridge plates. " + error.Message);
                        Dispose();
                        failed = true;
                        return;
                    }
                }
            }
        }

        private void Add(Plate plate)
        {
            if (railway == null)
                railway = Object.FindObjectOfType<RailwayMeshGenerator>();
            if (railway == null || BallastPreview.ActiveChunks == null || SleeperMesh == null)
                return;
            var chunks = BallastPreview.ActiveChunks.GetValue(railway) as Dictionary<Vector2Int, List<TrackChunk>>;
            var sleeperMesh = SleeperMesh.GetValue(railway) as Mesh;
            Sleeper sleeper;
            if (chunks == null || sleeperMesh == null || !FindThirdSleeper(plate.Line, chunks.Values, out sleeper))
                return;

            if (atlas == null)
                LoadAssets();
            Vector3 intoBridge = (plate.Line.Points[1] - plate.Line.Points[0]).normalized;
            Vector3 forward = Vector3.Dot(sleeper.Point.forward, intoBridge) >= 0f ? sleeper.Point.forward : -sleeper.Point.forward;
            Quaternion rotation = Quaternion.LookRotation(forward, sleeper.Point.up);
            Vector3 position = (Vector3)sleeper.Point.position +
                rotation * (Vector3.up * (sleeper.VerticalOffset + sleeperMesh.bounds.max.y + .006f));
            plate.Model = new GameObject(plate.Site.DisplayName + " aluminum plate");
            plate.Model.transform.SetParent(root.transform, false);
            plate.Model.transform.localPosition = position;
            plate.Model.transform.localRotation = rotation;
            plate.Model.AddComponent<MeshFilter>().sharedMesh = face;
            var shader = Shader.Find("Standard") ?? Shader.Find("Transparent/Cutout/Diffuse");
            if (shader == null)
                throw new InvalidOperationException("The aluminum plate cutout shader is missing.");
            int cell = plate.Site.plateIndex;
            plate.Material = new Material(shader) {
                mainTexture = atlas, mainTextureScale = new Vector2(1f / 8f, 1f / 16f),
                mainTextureOffset = new Vector2((cell % 8) / 8f, (15 - cell / 8) / 16f)
            };
            plate.Material.SetOverrideTag("RenderType", "TransparentCutout");
            plate.Material.EnableKeyword("_ALPHATEST_ON");
            plate.Material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            if (plate.Material.HasProperty("_Metallic"))
            {
                plate.Material.SetFloat("_Metallic", .35f);
                plate.Material.SetFloat("_Glossiness", .32f);
            }
            var renderer = plate.Model.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = plate.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private bool FindThirdSleeper(SurveyLine line, IEnumerable<List<TrackChunk>> cells, out Sleeper third)
        {
            Vector3 start = line.Points[0];
            Vector3 forward = (line.Points[1] - start).normalized;
            candidates.Clear();
            foreach (List<TrackChunk> cell in cells)
                foreach (TrackChunk chunk in cell)
                {
                    if (chunk == null || !chunk.isSleepers || chunk.track == null || chunk.track.baseType == null ||
                        chunk.pointSet == null || chunk.pointSet.points == null)
                        continue;
                    EquiPointSet.Point[] points = chunk.pointSet.points;
                    for (int i = Mathf.Max(0, chunk.minIndex); i <= chunk.maxIndex && i < points.Length; i++)
                    {
                        EquiPointSet.Point point = points[i];
                        Vector3 position = (Vector3)point.position;
                        if ((position - start).sqrMagnitude > 25f || Mathf.Abs(Vector3.Dot(forward, point.forward)) < .85f)
                            continue;
                        float station = line.Nearest(position, true);
                        if (station > 4f || (station < .01f && Vector3.Dot(position - start, forward) < -.025f))
                            continue;
                        Vector3 ignored;
                        Vector3 error = position - line.At(station, out ignored);
                        if (Mathf.Abs(error.y) > .7f)
                            continue;
                        error.y = 0f;
                        if (error.sqrMagnitude <= .09f)
                            candidates.Add(new Sleeper { Point = point, Station = station,
                                Error = error.sqrMagnitude, VerticalOffset = chunk.track.baseType.sleeperVerticalOffset });
                    }
                }
            candidates.Sort((a, b) => a.Station.CompareTo(b.Station));
            int count = 0;
            for (int i = 0; i < candidates.Count;)
            {
                Sleeper best = candidates[i++];
                float station = best.Station;
                while (i < candidates.Count && candidates[i].Station - station < .15f)
                {
                    if (candidates[i].Error < best.Error)
                        best = candidates[i];
                    i++;
                }
                if (++count == 3)
                {
                    third = best;
                    return true;
                }
            }
            third = default(Sleeper);
            return false;
        }

        private void LoadAssets()
        {
            atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!ImageConversion.LoadImage(atlas, File.ReadAllBytes(Path.Combine(modPath, "Textures", "Bridge_Plates.png")), true))
                throw new InvalidDataException("Could not decode the bridge plate artwork.");
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.anisoLevel = 8;
            face = new Mesh { name = "Aluminum bridge plate" };
            face.vertices = new[] { new Vector3(-.18f, 0, -.072f), new Vector3(-.18f, 0, .072f),
                new Vector3(.18f, 0, .072f), new Vector3(.18f, 0, -.072f) };
            face.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            face.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            face.RecalculateNormals();
            root = new GameObject("More Bridges aluminum plates");
            root.transform.position = OriginShift.currentMove;
            Object.DontDestroyOnLoad(root);
        }

        private static void Remove(Plate plate)
        {
            if (plate.Model != null)
            {
                plate.Model.SetActive(false);
                Object.Destroy(plate.Model);
                Object.Destroy(plate.Material);
                plate.Model = null;
                plate.Material = null;
            }
        }

        public void Dispose()
        {
            foreach (Plate plate in plates)
                Remove(plate);
            Object.Destroy(root);
            Object.Destroy(face);
            Object.Destroy(atlas);
        }
    }
}
