using System;
using System.Collections.Generic;
using System.Linq;
using DV.OriginShift;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace TrestleWorkshop
{
    [Serializable]
    internal sealed class BridgeSite
    {
        public string id = Guid.NewGuid().ToString("N");
        public string name = "New bridge";
        public string displayName;
        public int plateIndex = -1;
        public string DisplayName { get { return string.IsNullOrEmpty(displayName) ? name : displayName; } }
        public float spacing = 5.5f;
        public float deckOffset = -0.20f;
        public bool walkway;
        public bool steelViaduct;
        public float walkwayEndTrim;
        public bool preserveTurnout;
        public bool hideBallast = true;
        public bool footingsEstimated;
        public List<Vector3> path = new List<Vector3>();
        public List<Footing> footings = new List<Footing>();
        public List<Crossing> crossings = new List<Crossing>();
        public List<Crossing> steelCrossings = new List<Crossing>();
        public List<Vector3> steelPath = new List<Vector3>();
        public List<Footing> steelFootings = new List<Footing>();
        public List<SceneryKey> scenery = new List<SceneryKey>();
        public List<StockEnd> stockEnds = new List<StockEnd>();
        public List<StockSpan> stockSpans = new List<StockSpan>();

        internal BridgeSite ForSteel()
        {
            if (steelPath.Count == 0)
                return this;
            var site = (BridgeSite)MemberwiseClone();
            site.path = steelPath;
            site.footings = steelFootings;
            return site;
        }
    }

    [Serializable]
    internal sealed class StockEnd
    {
        public string scene = "";
        public string side = "";
        public Vector3 point = Vector3.zero;
    }

    [Serializable]
    internal sealed class StockSpan
    {
        public string scene = "";
        public string renderer = "";
        public string mesh = "";
        public Vector3 center;
        public Vector3 size;
        public int vertices;
        public int triangles;
        public int[] remove = new int[0];
    }

    [Serializable]
    internal sealed class Footing
    {
        public float station;
        public int leg;
        public bool found;
        public Vector3 ground;
    }

    [Serializable]
    internal sealed class Crossing
    {
        public float start = 0f;
        public float end = 0f;
        public float clearance = 7f;
        public bool hasLowerRail = false;
        public float lowerRail = 0f;

        public bool Contains(float station) { return station > start && station < end; }
    }

    [Serializable]
    internal sealed class SceneryKey
    {
        public string scene;
        public string hierarchy;
        public string mesh;
        public Vector3 center;
        public Vector3 size;

        public static SceneryKey From(MeshRenderer renderer)
        {
            return new SceneryKey {
                scene = renderer.gameObject.scene.name,
                hierarchy = Hierarchy(renderer.transform),
                mesh = renderer.GetComponent<MeshFilter>().sharedMesh.name,
                center = renderer.bounds.center - OriginShift.currentMove,
                size = renderer.bounds.size
            };
        }

        private static string Hierarchy(Transform transform)
        {
            var names = new Stack<string>();
            while (transform != null)
            {
                names.Push(transform.name);
                transform = transform.parent;
            }
            return string.Join("/", names.ToArray());
        }

        public bool Same(SceneryKey other)
        {
            return scene == other.scene && hierarchy == other.hierarchy && mesh == other.mesh &&
                (center - other.center).sqrMagnitude < 0.25f && (size - other.size).sqrMagnitude < 0.25f;
        }

        public static bool Eligible(MeshRenderer renderer, bool requireStreamingScene = true)
        {
            if (renderer == null || !renderer.enabled)
                return false;
            string sceneName = renderer.gameObject.scene.name;
            if (requireStreamingScene && !sceneName.StartsWith("Near_", StringComparison.OrdinalIgnoreCase) &&
                !sceneName.StartsWith("Far_", StringComparison.OrdinalIgnoreCase))
                return false;
            if (renderer.GetComponentInParent<RailTrack>() != null)
                return false;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null && renderer.bounds.size.sqrMagnitude > 0.25f;
        }
    }

    internal sealed class SurveyLine
    {
        public readonly List<Vector3> Points;
        public readonly float[] Stations;
        public float Length { get { return Stations[Stations.Length - 1]; } }

        public SurveyLine(IEnumerable<Vector3> points)
        {
            Points = new List<Vector3>();
            foreach (Vector3 point in points)
                if (Points.Count == 0 || (point - Points[Points.Count - 1]).sqrMagnitude > 0.0001f)
                    Points.Add(point);
            if (Points.Count < 2)
                throw new InvalidOperationException("Mark at least two points on the bridge track.");

            Stations = new float[Points.Count];
            for (int i = 1; i < Points.Count; i++)
                Stations[i] = Stations[i - 1] + Vector3.Distance(Points[i - 1], Points[i]);
        }

        public Vector3 At(float distance, out Vector3 right)
        {
            distance = Mathf.Clamp(distance, 0f, Length);
            int index = Array.BinarySearch(Stations, distance);
            int upper = Mathf.Clamp(index >= 0 ? index + 1 : ~index, 1, Points.Count - 1);
            Vector3 before = Points[upper - 1];
            Vector3 after = Points[upper];
            right = Vector3.Cross(Vector3.up, after - before).normalized;
            return Vector3.Lerp(before, after, Mathf.InverseLerp(Stations[upper - 1], Stations[upper], distance));
        }

        public float Nearest(Vector3 mark, bool horizontal)
        {
            float best = float.PositiveInfinity;
            float station = 0f;
            for (int i = 1; i < Points.Count; i++)
            {
                Vector3 a = Points[i - 1];
                Vector3 step = Points[i] - a;
                Vector3 offset = mark - a;
                if (horizontal)
                    step.y = offset.y = 0f;
                if (step.sqrMagnitude < 0.00001f)
                    continue;
                float t = Mathf.Clamp01(Vector3.Dot(offset, step) / step.sqrMagnitude);
                float error = (offset - t * step).sqrMagnitude;
                if (error < best)
                {
                    best = error;
                    station = Mathf.Lerp(Stations[i - 1], Stations[i], t);
                }
            }
            return station;
        }

    }

    internal static class TerrainSurvey
    {
        public static readonly float[] FootOffsets = { -2.59f, -0.82f, 0.82f, 2.59f };

        public static List<float> Stations(BridgeSite site, SurveyLine line)
        {
            if (site.spacing < 3f || site.spacing > 10f)
                throw new InvalidOperationException("Bent spacing must be between 3 and 10 metres.");
            if (line.Length < 5f || line.Length > 1500f)
                throw new InvalidOperationException("Bridge length must be between 5 and 1,500 metres.");
            var stations = new List<float> { 0.35f, line.Length - 0.35f };
            for (float station = site.spacing; station < line.Length - 1f; station += site.spacing)
                if (!site.crossings.Any(c => station > c.start - 0.8f && station < c.end + 0.8f))
                    stations.Add(station);
            foreach (Crossing crossing in site.crossings)
            {
                // Keep the bent face and its bolted boards outside the marked opening.
                stations.Add(crossing.start - 0.55f);
                stations.Add(crossing.end + 0.55f);
            }
            stations.Sort();
            return stations;
        }

    }

    internal static class SiteFiles
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
            Converters = { new SurveyVectorConverter() }
        };

        internal static TrestleCatalog DecodeCatalog(string json)
        {
            return JsonConvert.DeserializeObject<TrestleCatalog>(json, Settings);
        }
    }

    internal sealed class SurveyVectorConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType) { return objectType == typeof(Vector3); }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            Vector3 point = (Vector3)value;
            writer.WriteStartObject();
            writer.WritePropertyName("x");
            writer.WriteValue(point.x);
            writer.WritePropertyName("y");
            writer.WriteValue(point.y);
            writer.WritePropertyName("z");
            writer.WriteValue(point.z);
            writer.WriteEndObject();
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            JObject point = JObject.Load(reader);
            return new Vector3(ReadCoordinate(point, "x"), ReadCoordinate(point, "y"), ReadCoordinate(point, "z"));
        }

        private static float ReadCoordinate(JObject point, string axis)
        {
            JToken coordinate = point[axis];
            if (coordinate == null || (coordinate.Type != JTokenType.Float && coordinate.Type != JTokenType.Integer))
                throw new JsonSerializationException("Missing or invalid survey coordinate: " + axis);
            float value = coordinate.Value<float>();
            if (float.IsInfinity(value) || float.IsNaN(value))
                throw new JsonSerializationException("Invalid survey coordinate: " + axis);
            return value;
        }
    }
}

