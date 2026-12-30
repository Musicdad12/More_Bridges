using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TrestleWorkshop
{
    internal sealed class TimberGrain : IDisposable
    {
        public const int Handrail = 11;
        public const float RepeatLength = 3f;
        public const float WalkwayRepeatLength = 1.4f;
        private readonly Texture2D atlas;
        private readonly Texture2D seamless;
        private readonly Texture2D walkway;
        public readonly Material Material;
        public readonly Material RepeatingMaterial;
        public readonly Material WalkwayMaterial;
        private readonly string modPath;
        private readonly List<UnityEngine.Object> viaductAssets = new List<UnityEngine.Object>();
        public Material DirtyMetal { get; private set; }
        public Material PaintedMetal { get; private set; }
        public Material WoodDecking { get; private set; }
        public Material Concrete { get; private set; }
        public Material ConcretePier { get; private set; }
        public Material DeckTrussBlue { get; private set; }
        public Material DeckTrussStone { get; private set; }
        public Material DeckTrussBoards { get; private set; }
        public Material CoveredSiding { get; private set; }
        public Material CoveredRoof { get; private set; }
        public Material CoveredPier { get; private set; }

        public TimberGrain(string modPath)
        {
            this.modPath = modPath;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            if (shader == null)
                throw new InvalidOperationException("Could not load the timber shader.");
            atlas = new Texture2D(2, 2, TextureFormat.RGB24, true);
            seamless = new Texture2D(2, 2, TextureFormat.RGB24, true);
            walkway = new Texture2D(2, 2, TextureFormat.RGB24, true);
            try
            {
                string path = Path.Combine(modPath, "Textures", "Trestle_Wood.jpg");
                if (!ImageConversion.LoadImage(atlas, File.ReadAllBytes(path), true))
                    throw new InvalidDataException("Could not decode the timber texture atlas.");
                atlas.name = "More Bridges timber grains";
                atlas.wrapMode = TextureWrapMode.Clamp;
                atlas.filterMode = FilterMode.Trilinear;
                atlas.anisoLevel = 4;
                Material = new Material(shader) { name = "More Bridges timber", mainTexture = atlas };
                if (Material.HasProperty("_Glossiness"))
                    Material.SetFloat("_Glossiness", 0.12f);
                string seamlessPath = Path.Combine(modPath, "Textures", "Seamless_Weathered_Wood.png");
                if (!ImageConversion.LoadImage(seamless, File.ReadAllBytes(seamlessPath), true))
                    throw new InvalidDataException("Could not decode the repeating timber texture.");
                seamless.name = "More Bridges seamless timber grain";
                seamless.wrapMode = TextureWrapMode.Repeat;
                seamless.filterMode = FilterMode.Trilinear;
                seamless.anisoLevel = 8;
                RepeatingMaterial = new Material(Material) { name = "More Bridges repeating timber", mainTexture = seamless };
                string walkwayPath = Path.Combine(modPath, "Textures", "Walkway_Wood.jpg");
                if (!ImageConversion.LoadImage(walkway, File.ReadAllBytes(walkwayPath), true))
                    throw new InvalidDataException("Could not decode the walkway texture.");
                walkway.name = "More Bridges walkway wood";
                walkway.wrapMode = TextureWrapMode.Clamp;
                walkway.filterMode = FilterMode.Trilinear;
                walkway.anisoLevel = 8;
                WalkwayMaterial = new Material(Material) { name = "More Bridges walkway", mainTexture = walkway };
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void LoadViaductMaterials()
        {
            if (WoodDecking != null)
                return;
            try
            {
                DirtyMetal = LoadViaductMaterial("dirty metal texture-seamless.jpg", .45f, .28f);
                PaintedMetal = LoadViaductMaterial("painted metal texture-seamless.jpg", .30f, .32f);
                WoodDecking = LoadViaductMaterial("wood decking texture-seamless.jpg", 0f, .12f);
            }
            catch
            {
                DisposeViaductMaterials();
                throw;
            }
        }

        public void LoadConcretePier()
        {
            if (ConcretePier == null)
                ConcretePier = LoadViaductMaterial("Seamless grey floor concrete stone pavement texture.jpg", 0f, .12f);
        }

        public void LoadConcrete()
        {
            if (Concrete == null)
                Concrete = LoadViaductMaterial("Precast_Concrete.png", 0f, .18f);
            LoadConcretePier();
        }

        public void LoadDeckTruss()
        {
            LoadViaductMaterials();
            if (DeckTrussBlue == null)
            {
                DeckTrussBlue = new Material(PaintedMetal) { name = "Deck truss blue", color = new Color(.22f, .42f, .59f) };
                viaductAssets.Add(DeckTrussBlue);
            }
            if (DeckTrussStone == null)
                DeckTrussStone = LoadViaductMaterial("Deck_Truss_Masonry.png", 0f, .11f);
        }

        public void LoadDeckTrussBoards()
        {
            if (DeckTrussBoards == null)
                DeckTrussBoards = LoadViaductMaterial("old wood boards texture-seamless.png", 0f, .12f);
        }

        public void LoadCoveredBridge()
        {
            LoadViaductMaterials();
            if (CoveredPier == null)
                CoveredPier = LoadViaductMaterial("Covered_Fieldstone_Seamless.png", 0f, .12f);
            if (CoveredSiding != null)
                return;
            CoveredSiding = new Material(RepeatingMaterial)
                { name = "Weathered red painted timber", color = new Color(.78f, .31f, .25f) };
            CoveredRoof = new Material(DirtyMetal)
                { name = "Weathered covered bridge roofing", color = new Color(.41f, .43f, .43f) };
            CoveredRoof.SetFloat("_Metallic", .08f);
            CoveredRoof.SetFloat("_Glossiness", .14f);
            viaductAssets.Add(CoveredSiding);
            viaductAssets.Add(CoveredRoof);
        }

        private Material LoadViaductMaterial(string file, float metallic, float gloss)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, true);
            viaductAssets.Add(texture);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Path.Combine(modPath, "Textures", file)), true))
                throw new InvalidDataException("Could not decode " + file);
            texture.name = Path.GetFileNameWithoutExtension(file);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            var material = new Material(Material.shader) { name = texture.name, mainTexture = texture };
            viaductAssets.Add(material);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", gloss);
            return material;
        }

        private void DisposeViaductMaterials()
        {
            foreach (UnityEngine.Object asset in viaductAssets)
                UnityEngine.Object.Destroy(asset);
            viaductAssets.Clear();
            DirtyMetal = PaintedMetal = WoodDecking = Concrete = ConcretePier = DeckTrussBlue = DeckTrussStone = DeckTrussBoards = null;
            CoveredSiding = CoveredRoof = CoveredPier = null;
        }

        public static Vector2 Uv(int variant, float along, float across)
        {
            const float inset = 16f / 768f;
            return new Vector2((variant % 4 + Mathf.Lerp(inset, 1f - inset, along)) / 4f,
                (3 - variant / 4 + Mathf.Lerp(inset, 1f - inset, across)) / 4f);
        }

        public void Dispose()
        {
            DisposeViaductMaterials();
            if (Material != null)
                UnityEngine.Object.Destroy(Material);
            if (RepeatingMaterial != null)
                UnityEngine.Object.Destroy(RepeatingMaterial);
            if (WalkwayMaterial != null)
                UnityEngine.Object.Destroy(WalkwayMaterial);
            UnityEngine.Object.Destroy(atlas);
            UnityEngine.Object.Destroy(seamless);
            UnityEngine.Object.Destroy(walkway);
        }
    }
}
