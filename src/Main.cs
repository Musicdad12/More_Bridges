using System;
using System.Collections.Generic;
using System.Linq;
using TrestleWorkshop;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityModManagerNet;

namespace More_Bridges
{
    public enum BridgeType { Unset, Original, Wooden, Steel, Custom, ThroughTruss, Concrete, DeckTruss, Covered }
    public enum WalkwayMode { None = 1, OneSide, BothSides }

    public sealed class BridgeChoice
    {
        public string Id;
        public BridgeType Type;
    }

    public sealed class Settings : UnityModManager.ModSettings
    {
        public bool TrestleBridges;
        public BridgeType Type;
        public List<BridgeChoice> CustomBridges = new List<BridgeChoice>();
        public WalkwayMode Walkways = WalkwayMode.OneSide;

        public override void Save(UnityModManager.ModEntry entry)
        {
            Save(this, entry);
        }
    }

    public static class Main
    {
        private static Settings settings;
        private static LiveBridges live;
        private static TrestleCatalog catalog;
        private static string modPath;
        private static BridgeSite[] namedBridges;
        private static Dictionary<string, BridgeType> savedChoices;
        private static Dictionary<string, BridgeType> editedChoices;
        private static string openDropdown;
        private static string drawDropdown;
        private static Vector2 customScroll;
        private static string customStatus;
        private static readonly System.Random BridgeRandom = new System.Random();
        private static readonly string[] ModeLabels =
            { "", "Original DV Bridges", "Wooden Trestle Bridges", "Steel Deck Girder Bridges", "Custom Bridges", "Through Truss Bridges", "Precast Concrete Bridges", "Deck Truss Bridges", "Wooden Covered Bridges" };
        private static readonly int[] ModeOrder =
        {
            (int)BridgeType.Original, (int)BridgeType.DeckTruss, (int)BridgeType.Concrete, (int)BridgeType.Steel,
            (int)BridgeType.ThroughTruss, (int)BridgeType.Covered, (int)BridgeType.Wooden, (int)BridgeType.Custom
        };
        private static readonly string[] SiteLabels = { "", "Original DV", "Trestle Bridge", "Girder Bridge", "", "Through Truss", "Precast Concrete", "Deck Truss", "Wooden Covered" };
        private static readonly string[] WalkwayLabels = { "", "No walkways", "Walkways on one side", "Walkways on both sides" };
        private static readonly BridgeType[] RandomStyles =
            { BridgeType.Original, BridgeType.Wooden, BridgeType.Steel, BridgeType.ThroughTruss, BridgeType.Concrete, BridgeType.DeckTruss, BridgeType.Covered };
        private const float DropdownHeight = 26f;
        private const int BridgeColumns = 3;

        public static bool Load(UnityModManager.ModEntry entry)
        {
            catalog = TrestleCatalog.Read(entry.Path);
            modPath = entry.Path;
            settings = UnityModManager.ModSettings.Load<Settings>(entry);
            namedBridges = catalog.accepted.OrderBy(site => site.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            if (settings.Type == BridgeType.Unset)
            {
                settings.Type = settings.TrestleBridges ? BridgeType.Custom : BridgeType.Original;
                if (settings.TrestleBridges)
                    settings.CustomBridges = namedBridges.Select(site => new BridgeChoice
                        { Id = site.id, Type = site.steelViaduct ? BridgeType.Steel : BridgeType.Wooden }).ToList();
            }
            savedChoices = ReadChoices(settings);
            BridgeFootsteps.Install();
            entry.OnToggle = Toggle;
            entry.OnUpdate = (current, delta) =>
            {
                if (current.Active && live == null)
                    ApplyChoice();
            };
            entry.OnGUI = Draw;
            entry.OnSaveGUI = current => settings.Save(current);
            return true;
        }

        private static bool Toggle(UnityModManager.ModEntry entry, bool enabled)
        {
            if (enabled)
                ApplyChoice();
            else
                Stop();
            return true;
        }

        private static void Draw(UnityModManager.ModEntry entry)
        {
            drawDropdown = openDropdown;
            BridgeType previousMode = settings.Type;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Bridge type", GUILayout.Width(88f), GUILayout.Height(DropdownHeight));
            bool modeOpen = drawDropdown == "mode";
            Rect modeRect = GUILayoutUtility.GetRect(270f, DropdownHeight * (modeOpen ? ModeOrder.Length + 1 : 1),
                GUILayout.Width(270f));
            BridgeType selected = (BridgeType)Dropdown(modeRect, "mode", (int)settings.Type, ModeLabels, ModeOrder);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Walkways", GUILayout.Width(88f), GUILayout.Height(DropdownHeight));
            Rect walkwayRect = GUILayoutUtility.GetRect(270f, DropdownHeight * (drawDropdown == "walkways" ? WalkwayLabels.Length : 1),
                GUILayout.Width(270f));
            WalkwayMode walkways = (WalkwayMode)Dropdown(walkwayRect, "walkways", (int)settings.Walkways, WalkwayLabels);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (settings.Type == BridgeType.Custom)
                DrawCustom(entry);
            if (selected != settings.Type)
            {
                if (selected == BridgeType.Custom && savedChoices.Count == 0)
                {
                    BridgeType previous = settings.Type;
                    savedChoices = namedBridges.ToDictionary(site => site.id, site => previous);
                    StoreChoices();
                }
                editedChoices = null;
                customStatus = null;
                settings.Type = selected;
            }
            if (selected != previousMode || walkways != settings.Walkways)
            {
                settings.Walkways = walkways;
                if (entry.Active)
                    ApplyChoice();
                settings.Save(entry);
            }
        }

        private static int Dropdown(Rect area, string id, int value, string[] labels, int[] order = null)
        {
            bool expanded = drawDropdown == id;
            var button = new Rect(area.x, area.y, area.width, DropdownHeight);
            if (GUI.Button(button, labels[(int)value] + (expanded ? "  \u25B4" : "  \u25BE")))
                openDropdown = expanded ? null : id;
            if (expanded)
            {
                int row = 0;
                int count = order == null ? labels.Length - 1 : order.Length;
                for (int index = 0; index < count; index++)
                {
                    int i = order == null ? index + 1 : order[index];
                    if (labels[i].Length == 0)
                        continue;
                    button.y = area.y + ++row * DropdownHeight;
                    if (GUI.Button(button, labels[i]))
                    {
                        openDropdown = null;
                        value = i;
                    }
                }
            }
            return value;
        }

        private static void DrawCustom(UnityModManager.ModEntry entry)
        {
            if (editedChoices == null)
                editedChoices = namedBridges.ToDictionary(site => site.id, ResolveType);

            GUILayout.Space(6f);
            Rect divider = GUILayoutUtility.GetRect(0f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                Color previous = GUI.color;
                GUI.color = new Color(.55f, .55f, .55f);
                GUI.DrawTexture(divider, Texture2D.whiteTexture);
                GUI.color = previous;
            }
            GUILayout.Space(6f);

            customScroll = GUILayout.BeginScrollView(customScroll, GUILayout.Height(Mathf.Min(370f, Screen.height * 0.4f)));
            const float labelWidth = 140f;
            const float gap = 10f;
            const float gridWidth = 825f;
            for (int row = 0; row < namedBridges.Length; row += BridgeColumns)
            {
                int count = Mathf.Min(BridgeColumns, namedBridges.Length - row);
                int expandedRows = 0;
                for (int column = 0; column < count; column++)
                {
                    BridgeSite site = namedBridges[row + column];
                    if (site.id == drawDropdown)
                        expandedRows = RandomStyles.Length;
                }
                Rect band = GUILayoutUtility.GetRect(gridWidth, DropdownHeight * (1 + expandedRows) + 4f,
                    GUILayout.MinWidth(gridWidth), GUILayout.ExpandWidth(true));
                float cellWidth = (band.width - gap * (BridgeColumns - 1)) / BridgeColumns;
                for (int column = 0; column < count; column++)
                {
                    BridgeSite site = namedBridges[row + column];
                    float x = band.x + column * (cellWidth + gap);
                    var label = new Rect(x, band.y, labelWidth - 4f, DropdownHeight);
                    var button = new Rect(x + labelWidth, band.y, Mathf.Max(1f, cellWidth - labelWidth), DropdownHeight);
                    GUI.Label(label, new GUIContent(site.DisplayName, site.name));
                    BridgeType before = editedChoices[site.id];
                    BridgeType after = (BridgeType)Dropdown(button, site.id, (int)before, SiteLabels);
                    if (before != after)
                    {
                        editedChoices[site.id] = after;
                        customStatus = "Unsaved bridge selections";
                    }
                }
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            bool save = GUILayout.Button("Save Custom Bridges", GUILayout.Width(200f), GUILayout.Height(DropdownHeight));
            bool load = GUILayout.Button("Load Custom Bridges", GUILayout.Width(200f), GUILayout.Height(DropdownHeight));
            bool randomize = GUILayout.Button("Randomize Bridges", GUILayout.Width(170f), GUILayout.Height(DropdownHeight));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(customStatus ?? "");
            if (save)
            {
                savedChoices = new Dictionary<string, BridgeType>(editedChoices);
                StoreChoices();
                settings.Save(entry);
                customStatus = "Custom bridges saved";
            }
            else if (load)
            {
                savedChoices = ReadChoices(UnityModManager.ModSettings.Load<Settings>(entry));
                StoreChoices();
                editedChoices = null;
                openDropdown = null;
                customStatus = "Saved custom bridges loaded";
            }
            else if (randomize)
                RandomizeChoices();
            if ((save || load) && entry.Active)
                ApplyChoice();
        }

        private static void RandomizeChoices()
        {
            foreach (BridgeSite site in namedBridges)
                editedChoices[site.id] = RandomStyles[BridgeRandom.Next(RandomStyles.Length)];
            openDropdown = null;
            customStatus = "Randomized bridge selections. Save Custom Bridges to apply.";
        }

        private static Dictionary<string, BridgeType> ReadChoices(Settings source)
        {
            var choices = new Dictionary<string, BridgeType>();
            foreach (BridgeChoice choice in source.CustomBridges ?? new List<BridgeChoice>())
                if (choice != null && !string.IsNullOrEmpty(choice.Id) &&
                    Array.IndexOf(RandomStyles, choice.Type) >= 0)
                    choices[choice.Id] = choice.Type;
            return choices;
        }

        private static void StoreChoices()
        {
            settings.CustomBridges = namedBridges.Where(site => savedChoices.ContainsKey(site.id))
                .Select(site => new BridgeChoice { Id = site.id, Type = savedChoices[site.id] }).ToList();
        }

        private static BridgeType ResolveType(BridgeSite site)
        {
            if (settings.Type != BridgeType.Custom)
                return settings.Type;
            BridgeType value;
            return savedChoices.TryGetValue(site.id, out value) ? value : BridgeType.Original;
        }

        private static void ApplyChoice()
        {
            Stop();
            GameObject root = new GameObject("More Bridges controls");
            UnityEngine.Object.DontDestroyOnLoad(root);
            live = root.AddComponent<LiveBridges>();
            live.StartBridges(catalog, modPath, ResolveType, settings.Walkways);
        }

        private static void Stop()
        {
            if (live == null)
                return;
            live.enabled = false;
            UnityEngine.Object.Destroy(live.gameObject);
            live = null;
        }
    }

    public sealed class LiveBridges : MonoBehaviour
    {
        private readonly MapTest bridges = new MapTest();
        private BridgePlates plates;
        private float refreshAt = float.PositiveInfinity;
        private string last = "";
        private int lastStone = -1;
        private int lastSpans = -1;
        private int lastBallast = -1;
        private int lastBallastLod = -1;
        private string reviewMessage = "";
        private float showReviewUntil;

        internal void StartBridges(TrestleCatalog catalog, string modPath, Func<BridgeSite, BridgeType> resolveType, WalkwayMode walkways)
        {
            bridges.ModPath = modPath;
            bridges.Start(catalog, catalog.accepted, resolveType, walkways);
            BridgeFootsteps.Use(bridges);
            plates = new BridgePlates(catalog.accepted, modPath);
            SceneManager.sceneLoaded += SceneLoaded;
            Debug.Log("[More Bridges] Bridge replacements enabled at " + bridges.Count + " mapped sites.");
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if ((scene.name.StartsWith("Near_", StringComparison.Ordinal) ||
                scene.name.StartsWith("Far_", StringComparison.Ordinal)))
                refreshAt = Time.realtimeSinceStartup + 0.8f;
        }

        private void Update()
        {
            if (plates != null)
                plates.Tick();
            bridges.Tick();
            if (Time.realtimeSinceStartup >= refreshAt)
            {
                refreshAt = float.PositiveInfinity;
                bridges.RefreshScenery();
            }
            if (!bridges.HasSite)
            {
                last = "";
                CheckReviewKeys();
                return;
            }
            if (last != bridges.Label)
            {
                last = bridges.Label;
                lastStone = -1;
                lastSpans = -1;
                lastBallast = -1;
                lastBallastLod = -1;
                refreshAt = Time.realtimeSinceStartup + 1.2f;
            }
            if (lastStone != bridges.HiddenCount || lastSpans != bridges.SpanMaskCount || lastBallast != bridges.MaskedBallast ||
                lastBallastLod != bridges.MaskedBallastLod)
            {
                lastStone = bridges.HiddenCount;
                lastSpans = bridges.SpanMaskCount;
                lastBallast = bridges.MaskedBallast;
                lastBallastLod = bridges.MaskedBallastLod;
                Debug.Log("[More Bridges] " + last + " | stone spans " + lastSpans + "/" + bridges.ExpectedSpanMasks +
                    " | approach/scenery masks " + (lastStone - lastSpans) +
                    " | ballast masks " + lastBallast + " (distance meshes " + lastBallastLod + ")");
            }
            CheckReviewKeys();
        }

        private void CheckReviewKeys()
        {
            if (!Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))
                return;
            if (Input.GetKeyDown(KeyCode.F11))
                Review("OK");
            else if (Input.GetKeyDown(KeyCode.F12))
                Review("CHECK");
        }

        private void Review(string result)
        {
            try
            {
                reviewMessage = bridges.Review(result);
                Debug.Log("[More Bridges] " + reviewMessage);
            }
            catch (Exception error)
            {
                reviewMessage = "Could not save bridge review. " + error.Message;
                Debug.LogWarning("[More Bridges] " + reviewMessage);
            }
            showReviewUntil = Time.realtimeSinceStartup + 5f;
        }

        private void OnGUI()
        {
            if (Time.realtimeSinceStartup >= showReviewUntil)
                return;
            float width = Mathf.Min(640f, Screen.width - 32f);
            GUI.Box(new Rect((Screen.width - width) / 2f, 30f, width, 36f), reviewMessage);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            BridgeFootsteps.Release(bridges);
            bridges.Stop();
            if (plates != null)
            {
                plates.Dispose();
                plates = null;
            }
        }
    }
}
