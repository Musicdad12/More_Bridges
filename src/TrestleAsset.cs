using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed class TrestleAsset : IDisposable
    {
        private const int MaterialCount = 6;
        private readonly List<Material> materials = new List<Material>(MaterialCount);
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Mesh> walkwayColliders = new List<Mesh>(2);
        private readonly Dictionary<int, Mesh> retainingBoards = new Dictionary<int, Mesh>();

        public static TrestleAsset Load(string directory, TimberGrain timber)
        {
            var asset = new TrestleAsset();
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(Path.Combine(directory, "trestle.mesh"))))
                {
                    if (reader.ReadUInt32() != 0x34544647 || reader.ReadInt32() != MaterialCount)
                        throw new InvalidDataException("Unexpected trestle model data.");

                    int partCount = reader.ReadInt32();
                    if (partCount < 1 || partCount > 32)
                        throw new InvalidDataException("Invalid trestle model section count.");

                    asset.ReadMaterials(reader, timber);
                    for (int i = 0; i < partCount; i++)
                        asset.ReadPart(reader, i);

                    if (reader.BaseStream.Position != reader.BaseStream.Length)
                        throw new InvalidDataException("Unexpected trailing trestle model data.");
                }
                asset.ReadWalkwayColliders(directory);
                return asset;
            }
            catch
            {
                asset.Dispose();
                throw;
            }
        }

        private void ReadWalkwayColliders(string directory)
        {
            using (var reader = new BinaryReader(File.OpenRead(Path.Combine(directory, "walkway.collision"))))
            {
                if (reader.ReadUInt32() != 0x31574647)
                    throw new InvalidDataException("Unexpected walkway collision data.");

                string[] names = { "Walkway planks collision", "Walkway outer guardrail collision" };
                foreach (string name in names)
                {
                    int count = reader.ReadInt32();
                    int indexCount = reader.ReadInt32();
                    if (count < 8 || count > 4096 || indexCount < 36 || indexCount % 3 != 0 ||
                        12L * count + 2L * indexCount > reader.BaseStream.Length - reader.BaseStream.Position)
                        throw new InvalidDataException("Invalid walkway collision mesh size.");

                    var vertices = new Vector3[count];
                    for (int i = 0; i < count; i++)
                        vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

                    var indices = new int[indexCount];
                    for (int i = 0; i < indexCount; i++)
                    {
                        indices[i] = reader.ReadUInt16();
                        if (indices[i] >= count)
                            throw new InvalidDataException("Invalid walkway collision triangle.");
                    }

                    var mesh = new Mesh { name = name };
                    walkwayColliders.Add(mesh);
                    mesh.vertices = vertices;
                    mesh.triangles = indices;
                }

                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Unexpected trailing walkway collision data.");
            }
        }

        private void ReadMaterials(BinaryReader reader, TimberGrain timber)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Diffuse");
            if (shader == null)
                throw new InvalidOperationException("No compatible trestle shader loaded.");

            for (int i = 0; i < MaterialCount; i++)
            {
                Color color = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                float metallic = reader.ReadSingle();
                float smoothness = reader.ReadSingle();
                if (i < 2)
                {
                    materials.Add(timber.Material);
                    continue;
                }
                if (i == 4)
                {
                    materials.Add(timber.RepeatingMaterial);
                    continue;
                }
                if (i == 5)
                {
                    materials.Add(timber.WalkwayMaterial);
                    continue;
                }
                var material = new Material(shader) { name = "Goods Factory trestle material " + (i + 1) };
                materials.Add(material);
                material.color = color;
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", metallic);
                if (material.HasProperty("_Glossiness"))
                    material.SetFloat("_Glossiness", smoothness);
            }
        }

        private void ReadPart(BinaryReader reader, int part)
        {
            int count = reader.ReadInt32();
            if (count < 3 || count > 200000)
                throw new InvalidDataException("Invalid trestle mesh vertex count.");
            bool largeMesh = count > 65535;

            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            var mesh = new Mesh { name = "Goods Factory trestle section " + (part + 1) };
            meshes.Add(mesh);
            if (largeMesh)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.subMeshCount = MaterialCount;
            for (int material = 0; material < MaterialCount; material++)
            {
                int indexCount = reader.ReadInt32();
                long indexSize = largeMesh ? 4 : 2;
                if (indexCount < 0 || indexCount % 3 != 0 || indexSize * indexCount > reader.BaseStream.Length - reader.BaseStream.Position)
                    throw new InvalidDataException("Invalid trestle mesh index count.");

                var indices = new int[indexCount];
                for (int i = 0; i < indexCount; i++)
                {
                    indices[i] = largeMesh ? reader.ReadInt32() : reader.ReadUInt16();
                    if (indices[i] < 0 || indices[i] >= count)
                        throw new InvalidDataException("A trestle triangle could not be loaded.");
                }
                mesh.SetTriangles(indices, material, false);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
        }

        public void AddTo(Transform parent, bool collision)
        {
            Material[] sharedMaterials = materials.ToArray();
            foreach (Mesh mesh in meshes)
            {
                var part = new GameObject(mesh.name);
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = sharedMaterials;
            }

            if (!collision)
                return;
            foreach (Mesh mesh in walkwayColliders)
            {
                var part = new GameObject(mesh.name);
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        public GameObject AddRetainingBoards(Transform parent, Vector3[] centerline)
        {
            var group = new GameObject("Timber ballast retaining boards");
            group.transform.SetParent(parent, false);
            AddRetainingBoard(group.transform, new BallastEnd(centerline[0], centerline[1]));
            AddRetainingBoard(group.transform, new BallastEnd(centerline[centerline.Length - 1],
                centerline[centerline.Length - 2]));
            return group;
        }

        private void AddRetainingBoard(Transform parent, BallastEnd end)
        {
            int variant = (int)(unchecked((uint)(Mathf.RoundToInt(end.Position.x * 131f) ^
                Mathf.RoundToInt(end.Position.z * 719f))) % 11u);
            Mesh retainingBoard;
            if (!retainingBoards.TryGetValue(variant, out retainingBoard))
                retainingBoards.Add(variant, retainingBoard = CreateRetainingBoard(variant));
            var board = new GameObject("Approach ballast retaining board");
            board.transform.SetParent(parent, false);
            board.transform.localPosition = end.Position - Vector3.up * 0.54f + end.IntoBridge * 0.07f;
            board.transform.localRotation = Quaternion.LookRotation(end.IntoBridge, Vector3.up);
            board.AddComponent<MeshFilter>().sharedMesh = retainingBoard;
            board.AddComponent<MeshRenderer>().sharedMaterial = materials[0];
        }

        private static Mesh CreateRetainingBoard(int variant)
        {
            const float x = 2.0f;
            const float y = 0.38f;
            const float z = 0.12f;
            var corners = new[]
            {
                new Vector3(-x, -y, -z), new Vector3(x, -y, -z),
                new Vector3(x, y, -z), new Vector3(-x, y, -z),
                new Vector3(-x, -y, z), new Vector3(x, -y, z),
                new Vector3(x, y, z), new Vector3(-x, y, z)
            };
            int[] faces = { 0, 3, 2, 1, 4, 5, 6, 7, 0, 4, 7, 3,
                1, 2, 6, 5, 0, 1, 5, 4, 3, 7, 6, 2 };
            var vertices = new Vector3[24];
            var triangles = new int[36];
            var uv = new Vector2[24];
            for (int i = 0; i < faces.Length; i++)
            {
                Vector3 p = corners[faces[i]];
                vertices[i] = p;
                int side = i / 4;
                uv[i] = side == 2 || side == 4
                    ? TimberGrain.Uv(variant, 0.5f + p.z / (2 * z), 0.5f + p.y / (2 * y))
                    : TimberGrain.Uv(variant, 0.5f + p.x / (2 * x),
                        0.5f + (side < 2 ? p.y / (2 * y) : p.z / (2 * z)));
            }
            for (int face = 0; face < 6; face++)
            {
                int v = face * 4;
                int t = face * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Timber retaining board", vertices = vertices, triangles = triangles };
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes)
                UnityEngine.Object.Destroy(mesh);
            foreach (Mesh mesh in walkwayColliders)
                UnityEngine.Object.Destroy(mesh);
            for (int i = 2; i < Math.Min(materials.Count, 4); i++)
                UnityEngine.Object.Destroy(materials[i]);
            foreach (Mesh mesh in retainingBoards.Values)
                UnityEngine.Object.Destroy(mesh);
            retainingBoards.Clear();
            meshes.Clear();
            walkwayColliders.Clear();
            materials.Clear();
        }
    }
}
