using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using More_Bridges;
using DV.OriginShift;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityModManagerNet;

namespace TrestleWorkshop
{
    internal sealed class TrestleCatalog
    {
        public List<BridgeSite> accepted = new List<BridgeSite>();
        public List<BridgeSite> existingEstimates = new List<BridgeSite>();

        public static TrestleCatalog Read(string modDirectory)
        {
            return SiteFiles.DecodeCatalog(File.ReadAllText(Path.Combine(modDirectory, "bridge-sites.json")));
        }

    }

    internal sealed class MapTest
    {
        private sealed class Entry
        {
            public BridgeSite Site;
            public SurveyLine Line;
            public Bounds Bounds;
            public BridgeType Type;
            public bool UsesGoodsFactoryAsset { get { return Site.id == GoodsFactoryId && Type == BridgeType.Wooden; } }
        }

        private sealed class StoneMask
        {
            public MeshFilter Filter;
            public Mesh Original;
            public Mesh Clipped;
            public bool Hidden;
            public int[] Ranges;
        }

        private sealed class DistanceModel
        {
            public readonly List<UnityEngine.Object> Assets = new List<UnityEngine.Object>();
            public GameObject Root;
            public Vector3 Origin;
        }

        internal static readonly HashSet<string> DoubleTrackExclusions = new HashSet<string>
        {
            "Map Bridge 56", "Map Bridge 07", "Map Bridge 08", "Map Bridge 32",
            "Map Bridge 57", "Map Bridge 28", "Map Bridge 63", "Map Bridge 55",
            "Map Bridge 48", "Map Bridge 46"
        };
        private const string GoodsFactoryId = "2412049033b4548aa7c3c1bcfeacd2c2";
        private static readonly Vector3 GoodsFactoryOrigin = new Vector3(12585.959f, 179.257f, 10940.393f);
        private static readonly Vector3 SmTurnoutAbutment = new Vector3(10779.0254f, 158.8910f, 5766.7793f);
        private MeshRenderer smTurnoutStock;
        private GameObject smTurnoutExtension;
        private readonly FmTurnoutTerrain fmTurnoutTerrain = new FmTurnoutTerrain();
        private MeshRenderer fmTurnoutStone;
        private bool fmTerrainFailed;
        private readonly Dictionary<Entry, DistanceModel> distanceModels = new Dictionary<Entry, DistanceModel>();
        private readonly HashSet<MeshRenderer> currentScenery = new HashSet<MeshRenderer>();
        private int currentSpans;
        private TrestleAsset goodsFactory;
        private TimberGrain timber;
        public string ModPath;
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        private readonly List<MeshRenderer> hidden = new List<MeshRenderer>();
        private readonly Dictionary<MeshRenderer, StoneMask> stoneMasks = new Dictionary<MeshRenderer, StoneMask>();
        private readonly HashSet<string> reportedStoneIssues = new HashSet<string>();
        private readonly HashSet<string> failed = new HashSet<string>();
        private readonly HashSet<MeshRenderer> staticBallast = new HashSet<MeshRenderer>();
        private bool indexedBallast;
        private Entry current;
        private GameObject root;
        private BallastPreview ballast;
        private bool closePublished;
        private WalkwayMode walkways;
        private SurveyLine footstepLine;
        private Vector3 origin;
        private float nextCheck;
        public bool running;
        public int Count { get { return entries.Count; } }
        public int HiddenCount { get { return currentScenery.Count + SpanMaskCount; } }
        public int SpanMaskCount { get { return currentSpans; } }
        public int ExpectedSpanMasks { get { return current == null ? 0 : current.Site.stockSpans.Count; } }
        public string Label { get { return current == null ? "No test bridge nearby" : current.Site.DisplayName; } }
        public bool HasSite { get { return current != null; } }
        public bool PreparingBallast { get { return current != null && root != null && !closePublished; } }
        public bool Estimated { get { return current != null && current.Site.footingsEstimated; } }
        public int MaskedBallast { get { return ballast == null ? 0 : ballast.MaskedCount; } }
        public int MaskedBallastLod { get { return ballast == null ? 0 : ballast.LodMaskedCount; } }

        public bool TryGetFootstepDeck(Vector3 position, out bool onTrack, out bool steel, out Transform model)
        {
            onTrack = steel = false;
            model = null;
            if (!closePublished || root == null || current == null || footstepLine == null)
                return false;
            if (current.Type == BridgeType.Concrete)
                return false;
            Vector3 absolute = position - OriginShift.currentMove;
            float station = footstepLine.Nearest(absolute, true);
            Vector3 right;
            Vector3 center = footstepLine.At(station, out right);
            Vector3 offset = absolute - center;
            if (station < .25f || station > footstepLine.Length - .25f || Mathf.Abs(offset.y) > .62f)
                return false;
            float lateral = Mathf.Abs(Vector3.Dot(offset, right));
            onTrack = lateral <= 1.48f;
            bool byWalkway = walkways != WalkwayMode.None && footstepLine.Length >= 100f &&
                (walkways == WalkwayMode.BothSides || Vector3.Dot(offset, right) > 0f) &&
                lateral >= 1.48f && lateral <= 2.95f && station <= footstepLine.Length - current.Site.walkwayEndTrim;
            if (!onTrack && !byWalkway)
                return false;
            model = root.transform;
            steel = current.Type == BridgeType.Steel || current.Type == BridgeType.ThroughTruss || current.Type == BridgeType.DeckTruss;
            return true;
        }

        public void Start(TrestleCatalog catalog, IEnumerable<BridgeSite> sites, Func<BridgeSite, BridgeType> resolveType,
            WalkwayMode walkwayMode)
        {
            Stop();
            fmTerrainFailed = false;
            entries.Clear();
            failed.Clear();
            walkways = walkwayMode;
            var estimates = catalog.existingEstimates.ToDictionary(bridge => bridge.id);
            foreach (BridgeSite site in sites.OrderBy(bridge => bridge.footingsEstimated ||
                bridge.footings.Count == 0 || bridge.footings.Any(foot => !foot.found)))
            {
                BridgeType type = resolveType(site);
                if (type == BridgeType.Original || site.path.Count < 2)
                    continue;
                BridgeSite draft = type == BridgeType.Steel || type == BridgeType.ThroughTruss || type == BridgeType.Concrete ||
                    type == BridgeType.DeckTruss || type == BridgeType.Covered
                    ? site.ForSteel() : site;
                if (site.footings.Count == 0 || site.footings.Any(foot => !foot.found))
                {
                    BridgeSite estimate;
                    if (!estimates.TryGetValue(site.id, out estimate) || !SameLayout(site, estimate))
                        continue;
                    draft = new BridgeSite
                    {
                        id = site.id, name = site.name, displayName = site.displayName, path = site.path, footings = estimate.footings,
                        scenery = site.scenery, crossings = site.crossings, spacing = site.spacing,
                        deckOffset = site.deckOffset, walkway = site.walkway, hideBallast = site.hideBallast,
                        footingsEstimated = true, stockEnds = site.stockEnds, stockSpans = site.stockSpans,
                        walkwayEndTrim = site.walkwayEndTrim, preserveTurnout = site.preserveTurnout, steelViaduct = site.steelViaduct,
                        steelCrossings = site.steelCrossings, steelPath = site.steelPath, steelFootings = site.steelFootings
                    };
                }
                var line = new SurveyLine(draft.path);
                if (line.Length < 5f || line.Length > 1500f)
                    continue;
                if (entries.Any(entry => SameEnds(entry.Line.Points, line.Points)))
                    continue;
                var bounds = new Bounds(line.Points[0], Vector3.zero);
                foreach (Vector3 point in line.Points)
                    bounds.Encapsulate(point);
                entries.Add(new Entry { Site = draft, Line = line, Bounds = bounds, Type = type });
            }
            running = true;
            nextCheck = 0f;
        }

        private static bool SameLayout(BridgeSite a, BridgeSite b)
        {
            return a.path.SequenceEqual(b.path) && Mathf.Approximately(a.spacing, b.spacing) &&
                a.crossings.Count == b.crossings.Count &&
                a.crossings.Zip(b.crossings, (x, y) => x.start == y.start && x.end == y.end).All(match => match);
        }

        private static bool SameEnds(List<Vector3> a, List<Vector3> b)
        {
            return (Vector3.Distance(a[0], b[0]) < 5f && Vector3.Distance(a[a.Count - 1], b[b.Count - 1]) < 5f) ||
                (Vector3.Distance(a[0], b[b.Count - 1]) < 5f && Vector3.Distance(a[a.Count - 1], b[0]) < 5f);
        }

        private static float Score(Entry entry, Vector3 location)
        {
            Vector3 ignored;
            Vector3 offset = entry.Line.At(entry.Line.Nearest(location, true), out ignored) - location;
            offset.y *= 0.45f;
            return offset.magnitude;
        }

        public void Tick()
        {
            if (!running)
                return;
            if (!WorldStreamingInit.IsLoaded)
            {
                if (root != null || current != null || distanceModels.Count != 0)
                    ClearPreview();
                indexedBallast = false;
                staticBallast.Clear();
                RestoreSmTurnout();
                RestoreFmTurnout();
                return;
            }
            if (root == null && current != null && !failed.Contains(current.Site.id))
                ClearPreview();
            Vector3 move = OriginShift.currentMove;
            if (root != null && root.transform.position != origin + move)
                root.transform.position = origin + move;
            foreach (DistanceModel model in distanceModels.Values)
                if (model.Root != null && model.Root.transform.position != model.Origin + move)
                    model.Root.transform.position = model.Origin + move;

            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + 0.65f;
            Camera camera = PlayerManager.ActiveCamera;
            Transform observer = camera != null ? camera.transform : PlayerManager.PlayerTransform;
            if (observer == null)
            {
                camera = Camera.main;
                if (camera != null)
                    observer = camera.transform;
            }
            if (observer == null)
                return;
            Vector3 location = observer.position - move;
            if (!fmTerrainFailed && (location - FmTurnoutTerrain.Joint).sqrMagnitude < 700f * 700f)
                RefreshFmTurnout(move);
            if (smTurnoutExtension == null && (location - SmTurnoutAbutment).sqrMagnitude < 1350f * 1350f)
                ExtendSmTurnout();
            var doubleTrackMod = UnityModManager.FindMod("DoubleTrack");
            bool doubleTrack = doubleTrackMod != null && doubleTrackMod.Active;
            var nearby = new List<KeyValuePair<Entry, float>>();
            foreach (Entry candidate in entries)
            {
                if ((doubleTrack && DoubleTrackExclusions.Contains(candidate.Site.name)) || failed.Contains(candidate.Site.id))
                    continue;
                Vector3 floor = location;
                floor.y = Mathf.Clamp(location.y, candidate.Bounds.min.y, candidate.Bounds.max.y);
                if (candidate.Bounds.SqrDistance(floor) > 1350f * 1350f)
                    continue;
                float score = Score(candidate, location);
                if (score <= (distanceModels.ContainsKey(candidate) ? 1350f : 1200f))
                    nearby.Add(new KeyValuePair<Entry, float>(candidate, score));
            }
            nearby.Sort((a, b) => a.Value.CompareTo(b.Value));
            Entry nearest = nearby.FirstOrDefault(pair => pair.Value <= 240f).Key;
            if (current != null && nearby.Any(pair => pair.Key == current && pair.Value <= 265f) &&
                (nearest == null || Score(current, location) <= Score(nearest, location) + 25f))
                nearest = current;
            bool closeChanged = nearest != current;
            bool changed = closeChanged;
            if (closeChanged)
                SetCloseModel(nearest);
            var wanted = new HashSet<Entry>(nearby.Where(pair => pair.Key != current).Take(10).Select(pair => pair.Key));
            if (PreparingBallast && distanceModels.ContainsKey(current))
                wanted.Add(current);
            foreach (Entry entry in distanceModels.Keys.Where(entry => !wanted.Contains(entry)).ToArray())
            {
                DistanceModel model = distanceModels[entry];
                DestroyModel(model.Root, model.Assets);
                distanceModels.Remove(entry);
                changed = true;
            }
            Entry pending = nearby.Select(pair => pair.Key).FirstOrDefault(entry => wanted.Contains(entry) &&
                !distanceModels.ContainsKey(entry));
            if (pending != null)
            {
                var model = new DistanceModel { Root = new GameObject("More Bridges distance model") };
                try
                {
                    model.Origin = Attach(pending, model.Root, model.Assets, true);
                    distanceModels.Add(pending, model);
                    changed = true;
                }
                catch (Exception error)
                {
                    DestroyModel(model.Root, model.Assets);
                    failed.Add(pending.Site.id);
                    Debug.LogWarning("[More Bridges] " + pending.Site.name + " distance model failed. " + error.Message);
                }
            }
            if (changed)
                RefreshScenery(closeChanged);
        }

        private void SetCloseModel(Entry nearest)
        {
            DestroyModel(root, assets);
            root = null;
            ballast = null;
            closePublished = false;
            footstepLine = null;
            current = nearest;
            if (nearest == null)
                return;
            try
            {
                root = new GameObject("More Bridges " + nearest.Site.name);
                origin = Attach(nearest, root, assets, false);
                if (nearest.Type == BridgeType.Concrete)
                {
                    PublishCloseModel(root);
                    return;
                }
                foreach (Transform part in root.transform)
                    part.gameObject.SetActive(false);
                ballast = root.AddComponent<BallastPreview>();
                Vector3[] points = nearest.UsesGoodsFactoryAsset ?
                    ReadGoodsFactoryCenterline() : nearest.Line.Points.Select(point => point - origin).ToArray();
                footstepLine = nearest.UsesGoodsFactoryAsset
                    ? new SurveyLine(points.Select(point => point + origin)) : nearest.Line;
                GameObject preparing = root;
                ballast.Initialize(points, nearest.Site.name, origin, () => PublishCloseModel(preparing));
            }
            catch (Exception error)
            {
                failed.Add(nearest.Site.id);
                DestroyModel(root, assets);
                root = null;
                ballast = null;
                Debug.LogWarning("[More Bridges] Skipped " + nearest.Site.name + ": " + error.Message);
            }
        }

        private void PublishCloseModel(GameObject prepared)
        {
            if (prepared == null || root != prepared || current == null)
                return;
            DistanceModel old;
            if (distanceModels.TryGetValue(current, out old))
            {
                distanceModels.Remove(current);
                DestroyModel(old.Root, old.Assets);
            }
            closePublished = true;
            foreach (Transform part in prepared.transform)
                part.gameObject.SetActive(true);
            RefreshScenery(false);
        }

        private Vector3 Attach(Entry entry, GameObject model, List<UnityEngine.Object> modelAssets, bool distant)
        {
            if (timber == null)
                timber = new TimberGrain(ModPath);
            if (!entry.UsesGoodsFactoryAsset)
            {
                DraftTrestle draft = DraftTrestle.Build(entry.Site, entry.Line, entry.Type == BridgeType.Steel, distant,
                    truss: entry.Type == BridgeType.ThroughTruss, walkways: walkways, concrete: entry.Type == BridgeType.Concrete,
                    deckTruss: entry.Type == BridgeType.DeckTruss, covered: entry.Type == BridgeType.Covered);
                draft.Attach(model, modelAssets, timber);
                return draft.Origin;
            }
            if (goodsFactory == null)
                goodsFactory = TrestleAsset.Load(Path.Combine(ModPath, "GoodsFactory"), timber);
            model.transform.position = GoodsFactoryOrigin + OriginShift.currentMove;
            goodsFactory.AddTo(model.transform, false);
            Vector3[] centerline = ReadGoodsFactoryCenterline();
            var surveyed = new SurveyLine(centerline.Select(point => point + GoodsFactoryOrigin));
            DraftTrestle.AttachWalkways(entry.Site, surveyed, distant, walkways, model, modelAssets, timber);
            if (!distant)
                goodsFactory.AddRetainingBoards(model.transform, centerline);
            return GoodsFactoryOrigin;
        }

        private Vector3[] ReadGoodsFactoryCenterline()
        {
            using (var reader = new BinaryReader(File.OpenRead(Path.Combine(ModPath, "GoodsFactory", "centerline.points"))))
            {
                int count = reader.ReadInt32();
                if (count < 2 || 4L + count * 12L != reader.BaseStream.Length)
                    throw new InvalidDataException("Invalid Goods Factory centerline.");
                var points = new Vector3[count];
                for (int i = 0; i < count; i++)
                    points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                return points;
            }
        }

        private static IEnumerable<MeshRenderer> RenderersIn(string name, bool sceneryOnly = true)
        {
            string tile = TileName(name);
            var roots = new HashSet<GameObject>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && TileName(scene.name) == tile)
                    roots.UnionWith(scene.GetRootGameObjects());
            }

            // Streamed tile roots can also be moved under the origin-shift content.
            foreach (string rootName in new[] { tile, tile + "_LFS" })
            {
                var root = GameObject.Find(rootName);
                if (root != null)
                    roots.Add(root);
            }
            var seen = new HashSet<MeshRenderer>();
            foreach (GameObject sceneRoot in roots)
                foreach (MeshRenderer renderer in sceneRoot.GetComponentsInChildren<MeshRenderer>())
                    if (seen.Add(renderer) && (!sceneryOnly || SceneryKey.Eligible(renderer, false)))
                        yield return renderer;
        }

        private static string TileName(string name)
        {
            return name.EndsWith("_LFS", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name;
        }

        private void ExtendSmTurnout()
        {
            const string name = "Far_viaduct_bridge Start Object(Clone)";
            const string meshName = "viaduct_bridge_E_01";
            MeshRenderer[] candidates = RenderersIn("Far__x10_z5", false).Where(renderer =>
                renderer.name == name &&
                (renderer.transform.position - OriginShift.currentMove - SmTurnoutAbutment).sqrMagnitude < 1f)
                .Take(2).ToArray();
            if (candidates.Length != 1)
                return;
            MeshRenderer stock = candidates[0];
            MeshFilter filter = stock.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            if (stock.forceRenderingOff || mesh == null || mesh.name != meshName ||
                Mathf.Abs(mesh.bounds.min.z + 17f) > .10f || Mathf.Abs(mesh.bounds.max.z) > .10f)
                return;

            // Reuse the stock abutment and material. Its local origin is at the main span,
            // so extending along local Z brings the original shape to the far bank.
            var item = new GameObject("SM Bridge 04 stock turnout abutment");
            item.layer = stock.gameObject.layer;
            item.transform.SetParent(stock.transform, false);
            item.transform.localScale = new Vector3(1f, 1f, 2.75f);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rendererCopy = item.AddComponent<MeshRenderer>();
            rendererCopy.sharedMaterials = stock.sharedMaterials;
            rendererCopy.shadowCastingMode = stock.shadowCastingMode;
            rendererCopy.receiveShadows = stock.receiveShadows;
            stock.forceRenderingOff = true;
            smTurnoutStock = stock;
            smTurnoutExtension = item;
        }

        private void RestoreSmTurnout()
        {
            if (smTurnoutStock != null)
                smTurnoutStock.forceRenderingOff = false;
            if (smTurnoutExtension != null)
            {
                smTurnoutExtension.SetActive(false);
                UnityEngine.Object.Destroy(smTurnoutExtension);
            }
            smTurnoutStock = null;
            smTurnoutExtension = null;
        }

        private void RefreshFmTurnout(Vector3 worldShift)
        {
            try
            {
                if (!fmTurnoutTerrain.ApplyLoadedTerrain(worldShift))
                {
                    if (fmTurnoutStone != null)
                        fmTurnoutStone.forceRenderingOff = false;
                    fmTurnoutStone = null;
                    return;
                }
                if (fmTurnoutStone != null)
                    return;
                MeshRenderer[] matches = RenderersIn("Far__x6_z5", false).Where(renderer =>
                    renderer.name == "Far_viaduct_bridge End Object(Clone)" &&
                    (renderer.transform.position - worldShift - FmTurnoutTerrain.Joint).sqrMagnitude < 1f)
                    .Take(2).ToArray();
                if (matches.Length == 1 && !matches[0].forceRenderingOff)
                {
                    fmTurnoutStone = matches[0];
                    fmTurnoutStone.forceRenderingOff = true;
                }
            }
            catch (Exception error)
            {
                fmTerrainFailed = true;
                RestoreFmTurnout();
                Debug.LogWarning("[More Bridges] Could not raise the terrain under FM Bridge 03: " + error.Message);
            }
        }

        private void RestoreFmTurnout()
        {
            if (fmTurnoutStone != null)
                fmTurnoutStone.forceRenderingOff = false;
            fmTurnoutStone = null;
            fmTurnoutTerrain.Restore();
        }

        public void RefreshScenery(bool refreshBallast = true)
        {
            RevealScenery();
            currentScenery.Clear();
            var visible = distanceModels.Keys.ToList();
            if (current != null && root != null)
            {
                if (closePublished)
                    visible.Add(current);
                if (refreshBallast && ballast != null)
                    RefreshBallastScenery();
            }
            var tiles = new Dictionary<string, MeshRenderer[]>();
            Func<string, MeshRenderer[]> fromTile = tile =>
            {
                MeshRenderer[] renderers;
                if (!tiles.TryGetValue(tile, out renderers))
                    tiles.Add(tile, renderers = RenderersIn(tile).ToArray());
                return renderers;
            };
            RefreshStoneSpans(visible, fromTile);
            foreach (Entry entry in visible)
            {
                HideApproaches(entry, fromTile);
            }
        }

        private void HideApproaches(Entry entry, Func<string, MeshRenderer[]> fromTile)
        {
            foreach (var group in entry.Site.scenery.GroupBy(key => key.scene))
            {
                var choices = fromTile(group.Key)
                    .Where(renderer => entry.Type != BridgeType.Concrete || !BallastPreview.IsStaticBallast(renderer))
                    .Select(renderer => new { renderer, key = SceneryKey.From(renderer) }).ToArray();
                foreach (SceneryKey saved in group)
                {
                    if (entry.Site.stockSpans.Count != 0 && saved.mesh.StartsWith("GridCoordinates", StringComparison.Ordinal))
                        continue;
                    var possible = choices.Where(choice => MatchesSavedScenery(saved, choice.key)).Take(2).ToArray();
                    if (possible.Length == 1)
                        Hide(possible[0].renderer, entry == current);
                }
            }
            foreach (var group in entry.Site.stockEnds.GroupBy(end => end.scene))
            {
                var candidates = fromTile(group.Key).Where(renderer => renderer.name.StartsWith(
                    "Far_viaduct_bridge ", StringComparison.Ordinal)).ToArray();
                foreach (StockEnd end in group)
                {
                    MeshRenderer[] matches = candidates.Where(renderer =>
                        renderer.name == "Far_viaduct_bridge " + end.side + " Object(Clone)" &&
                        (renderer.transform.position - OriginShift.currentMove - end.point).sqrMagnitude < 2.25f)
                        .Take(2).ToArray();
                    if (matches.Length == 1)
                        Hide(matches[0], entry == current);
                }
            }
        }

        private void RefreshStoneSpans(List<Entry> visible, Func<string, MeshRenderer[]> fromTile)
        {
            var wanted = new Dictionary<MeshRenderer, List<StockSpan>>();
            var close = new HashSet<MeshRenderer>();
            currentSpans = 0;
            foreach (Entry entry in visible)
                foreach (StockSpan span in entry.Site.stockSpans)
                {
                    MeshRenderer[] matches = fromTile(span.scene).Where(candidate => MatchesStoneSpan(candidate, span)).Take(2).ToArray();
                    if (matches.Length != 1)
                        continue;
                    MeshRenderer renderer = matches[0];
                    List<StockSpan> spans;
                    if (!wanted.TryGetValue(renderer, out spans))
                        wanted.Add(renderer, spans = new List<StockSpan>());
                    spans.Add(span);
                    if (entry == current)
                        close.Add(renderer);
                }
            foreach (MeshRenderer renderer in stoneMasks.Keys.ToArray())
            {
                StoneMask mask = stoneMasks[renderer];
                if (renderer != null && wanted.ContainsKey(renderer) && mask.Filter != null &&
                    mask.Filter.sharedMesh == (mask.Hidden ? mask.Original : mask.Clipped))
                    continue;
                RestoreStoneSpan(renderer, mask);
                stoneMasks.Remove(renderer);
            }
            foreach (var pair in wanted)
            {
                MeshRenderer renderer = pair.Key;
                StockSpan span = pair.Value[0];
                try
                {
                    int[] ranges = MergeRanges(pair.Value);
                    StoneMask prior;
                    if (stoneMasks.TryGetValue(renderer, out prior) && !ranges.SequenceEqual(prior.Ranges))
                    {
                        RestoreStoneSpan(renderer, prior);
                        stoneMasks.Remove(renderer);
                    }
                    if (!stoneMasks.ContainsKey(renderer))
                        MaskStoneSpan(renderer, span, ranges);
                    if (close.Contains(renderer) && stoneMasks.ContainsKey(renderer))
                        currentSpans++;
                }
                catch (Exception error)
                {
                    if (reportedStoneIssues.Add(span.scene + "/" + span.renderer))
                        Debug.LogWarning("[More Bridges] Could not mask " + span.scene + "/" + span.renderer + ". " + error.Message);
                }
            }
        }

        private static int[] MergeRanges(List<StockSpan> spans)
        {
            if (spans.Count == 1)
                return spans[0].remove;
            var sections = new List<KeyValuePair<int, int>>();
            foreach (StockSpan span in spans)
                for (int i = 0; i + 1 < span.remove.Length; i += 2)
                    sections.Add(new KeyValuePair<int, int>(span.remove[i], span.remove[i] + span.remove[i + 1]));
            sections.Sort((a, b) => a.Key.CompareTo(b.Key));
            var merged = new List<int>();
            foreach (var section in sections)
            {
                int last = merged.Count - 2;
                if (last >= 0 && section.Key <= merged[last] + merged[last + 1])
                    merged[last + 1] = Math.Max(merged[last + 1], section.Value - merged[last]);
                else
                {
                    merged.Add(section.Key);
                    merged.Add(section.Value - section.Key);
                }
            }
            return merged.ToArray();
        }

        private static bool MatchesStoneSpan(MeshRenderer renderer, StockSpan span)
        {
            if (renderer.name != span.renderer || renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null ||
                !renderer.sharedMaterial.name.StartsWith("bridge_bricks", StringComparison.OrdinalIgnoreCase))
                return false;
            Bounds bounds = renderer.bounds;
            return (bounds.center - OriginShift.currentMove - span.center).sqrMagnitude < 4f &&
                (bounds.size - span.size).sqrMagnitude < 4f;
        }

        private void MaskStoneSpan(MeshRenderer renderer, StockSpan span, int[] ranges)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh original = filter == null ? null : filter.sharedMesh;
            if (original == null)
                return;
            var mask = new StoneMask { Filter = filter, Original = original, Ranges = ranges };
            int removed = 0;
            int previousEnd = 0;
            for (int i = 0; i + 1 < ranges.Length; i += 2)
            {
                int start = ranges[i], count = ranges[i + 1];
                if (start < previousEnd || count <= 0 || start > span.triangles - count)
                    throw new InvalidOperationException("Invalid stone mask ranges.");
                removed += count;
                previousEnd = start + count;
            }
            if (removed == span.triangles)
            {
                if (renderer.forceRenderingOff)
                    return;
                renderer.forceRenderingOff = true;
                mask.Hidden = true;
            }
            else
            {
                if ((original.name != span.mesh && original.name != span.mesh + "(Clone)") ||
                    original.vertexCount != span.vertices ||
                    original.subMeshCount != 1 || original.GetTopology(0) != MeshTopology.Triangles ||
                    original.GetIndexCount(0) != span.triangles * 3L)
                    throw new InvalidOperationException("The shared stone mesh differs from the mapped mesh (" +
                        original.name + ", " + original.vertexCount + " vertices).");
                if (!original.isReadable || renderer.isPartOfStaticBatch)
                    throw new InvalidOperationException("The stone mesh is shared with other scenery and cannot be edited safely.");
                int[] indices = original.GetTriangles(0);
                var retained = new List<int>((span.triangles - removed) * 3);
                int cursor = 0;
                for (int i = 0; i + 1 < ranges.Length; i += 2)
                {
                    int start = ranges[i] * 3;
                    for (; cursor < start; cursor++)
                        retained.Add(indices[cursor]);
                    cursor = start + ranges[i + 1] * 3;
                }
                for (; cursor < indices.Length; cursor++)
                    retained.Add(indices[cursor]);
                Mesh clipped = UnityEngine.Object.Instantiate(original);
                try
                {
                    if (original.vertexCount > 65535 && clipped.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                        clipped.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    clipped.SetTriangles(retained, 0, false);
                    mask.Clipped = clipped;
                    filter.sharedMesh = clipped;
                }
                catch
                {
                    UnityEngine.Object.Destroy(clipped);
                    throw;
                }
            }
            stoneMasks.Add(renderer, mask);
        }

        private static void RestoreStoneSpan(MeshRenderer renderer, StoneMask mask)
        {
            if (mask.Hidden && renderer != null)
                renderer.forceRenderingOff = false;
            if (mask.Clipped != null)
            {
                if (mask.Filter != null && mask.Filter.sharedMesh == mask.Clipped)
                    mask.Filter.sharedMesh = mask.Original;
                UnityEngine.Object.Destroy(mask.Clipped);
            }
        }

        private void RefreshBallastScenery()
        {
            // Stock and modded distance meshes can live outside the streamed tile roots.
            if (!indexedBallast)
            {
                indexedBallast = true;
                staticBallast.UnionWith(UnityEngine.Object.FindObjectsOfType<MeshRenderer>()
                    .Where(BallastPreview.IsStaticBallast));
            }
            staticBallast.RemoveWhere(renderer => renderer == null);
            var tiles = new HashSet<Vector2Int>();
            foreach (Vector3 point in current.Line.Points)
            {
                for (int x = Mathf.FloorToInt((point.x - 8f) / 1024f); x <= Mathf.FloorToInt((point.x + 8f) / 1024f); x++)
                    for (int z = Mathf.FloorToInt((point.z - 8f) / 1024f); z <= Mathf.FloorToInt((point.z + 8f) / 1024f); z++)
                        tiles.Add(new Vector2Int(x, z));
            }
            foreach (Vector2Int tile in tiles)
            {
                string suffix = "_x" + tile.x + "_z" + tile.y;
                staticBallast.UnionWith(RenderersIn("Far_" + suffix, false).Where(BallastPreview.IsStaticBallast));
                staticBallast.UnionWith(RenderersIn("Near_" + suffix, false).Where(BallastPreview.IsStaticBallast));
            }
            ballast.AddStaticBallast(staticBallast);
        }

        private static bool MatchesSavedScenery(SceneryKey saved, SceneryKey loaded)
        {
            if (saved.Same(loaded))
                return true;
            return (loaded.hierarchy.EndsWith("/" + saved.hierarchy, StringComparison.Ordinal) ||
                    TileName(saved.scene) == TileName(loaded.scene)) &&
                saved.mesh == loaded.mesh && (saved.center - loaded.center).sqrMagnitude < 0.25f &&
                (saved.size - loaded.size).sqrMagnitude < 0.25f;
        }

        private void Hide(MeshRenderer mesh, bool close)
        {
            if (close && mesh != null)
                currentScenery.Add(mesh);
            if (mesh != null && !mesh.forceRenderingOff)
            {
                mesh.forceRenderingOff = true;
                hidden.Add(mesh);
            }
        }

        private void RevealScenery()
        {
            foreach (MeshRenderer renderer in hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            hidden.Clear();
        }

        private void ClearPreview()
        {
            RevealScenery();
            foreach (var item in stoneMasks)
                RestoreStoneSpan(item.Key, item.Value);
            stoneMasks.Clear();
            DestroyModel(root, assets);
            foreach (DistanceModel model in distanceModels.Values)
                DestroyModel(model.Root, model.Assets);
            distanceModels.Clear();
            currentScenery.Clear();
            currentSpans = 0;
            ballast = null;
            closePublished = false;
            footstepLine = null;
            root = null;
            current = null;
        }

        private static void DestroyModel(GameObject model, List<UnityEngine.Object> modelAssets)
        {
            if (model != null)
            {
                model.SetActive(false);
                UnityEngine.Object.Destroy(model);
            }
            foreach (UnityEngine.Object asset in modelAssets)
                UnityEngine.Object.Destroy(asset);
            modelAssets.Clear();
        }

        public void Stop()
        {
            running = false;
            RestoreSmTurnout();
            RestoreFmTurnout();
            ClearPreview();
            if (goodsFactory != null)
            {
                goodsFactory.Dispose();
                goodsFactory = null;
            }
            if (timber != null)
            {
                timber.Dispose();
                timber = null;
            }
        }

        public string Review(string result)
        {
            if (current == null)
                return "Move closer to a mapped bridge first.";
            string directory = Path.Combine(Application.persistentDataPath, "TrestleWorkshop");
            WriteReview(directory, current.Site, result);
            return current.Site.DisplayName + (result == "OK" ? " marked Good." : " marked Check.");
        }

        internal static void WriteReview(string directory, BridgeSite site, string result)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "map-test-review.tsv");
            Vector3 point = site.path[site.path.Count / 2];
            string name = site.name.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            using (var report = new StreamWriter(path, true))
            {
                if (report.BaseStream.Length == 0)
                    report.WriteLine("timestamp\tstatus\tname\tid\tx\tz");
                report.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:o}\t{1}\t{2}\t{3}\t{4:F1}\t{5:F1}",
                    DateTimeOffset.Now, result, name, site.id, point.x, point.z));
            }
        }

    }
}

