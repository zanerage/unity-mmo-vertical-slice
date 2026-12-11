using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MmoSlice.EditorTools
{
    public static partial class DemoBuilder
    {
        #region State

        private sealed class RenderingContent
        {
            public UniversalRenderPipelineAsset Pipeline;
            public VolumeProfile Profile;
        }

        private sealed class ArtContent
        {
            public Material Ground;
            public Material Plaza;
            public Material Dirt;
            public Material Gravel;
            public Material Entity;
            public Material Steel;
            public Material Dark;
            public Material Trunk;
            public Material Leaves;
            public Material LeavesDark;
            public Material Rock;
            public Material Wall;
            public Material Roof;
            public Material Stone;
            public Material Glow;
            public Material Eye;
            public Material TargetRing;
            public Material OwnerRing;
            public Material GhostRing;
            public Material FxRing;
            public Material Beam;
        }

        #endregion

        #region Private Methods

        private static RenderingContent BuildRendering()
        {
            string rendererPath = SettingsFolder + "/DemoRenderer.asset";
            string pipelinePath = SettingsFolder + "/DemoPipeline.asset";
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);

            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rendererData);

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);

            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }

            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 70f;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;

            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                QualitySettings.renderPipeline = pipeline;
            }

            string profilePath = SettingsFolder + "/DemoVolume.asset";

            if (File.Exists(profilePath))
            {
                AssetDatabase.DeleteAsset(profilePath);
            }

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            Bloom bloom = AddOverride<Bloom>(profile);
            bloom.intensity.Override(0.7f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);

            Vignette vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.4f);

            Tonemapping tonemapping = AddOverride<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments color = AddOverride<ColorAdjustments>(profile);
            color.postExposure.Override(0.15f);
            color.contrast.Override(10f);
            color.saturation.Override(8f);

            EditorUtility.SetDirty(profile);
            return new RenderingContent { Pipeline = pipeline, Profile = profile };
        }

        private static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static ArtContent BuildArt()
        {
            Texture2D groundTexture = CreateTexture("Ground", 256, false, (x, y) =>
            {
                float noise = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.5f + Mathf.PerlinNoise(x * 0.17f + 40f, y * 0.17f + 12f) * 0.3f + Mathf.PerlinNoise(x * 0.6f, y * 0.6f) * 0.2f;
                Color low = new Color(0.25f, 0.36f, 0.2f);
                Color high = new Color(0.4f, 0.5f, 0.26f);
                return Color.Lerp(low, high, noise);
            });

            Texture2D ringTexture = CreateTexture("Ring", 128, true, (x, y) =>
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 63.5f;
                float band = Smooth(0.72f, 0.82f, distance) * (1f - Smooth(0.9f, 0.99f, distance));
                float inner = (1f - Smooth(0f, 0.82f, distance)) * 0.08f;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(band + inner));
            });

            Texture2D softTexture = CreateTexture("SoftRing", 128, true, (x, y) =>
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 63.5f;
                float band = Smooth(0.45f, 0.9f, distance) * (1f - Smooth(0.9f, 1f, distance));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(band));
            });

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            ArtContent art = new ArtContent();

            art.Ground = Lit("Ground", lit, Color.white, 0.05f);
            art.Ground.SetTexture("_BaseMap", groundTexture);
            art.Ground.SetTextureScale("_BaseMap", new Vector2(14f, 14f));
            art.Plaza = Lit("Plaza", lit, new Color(0.56f, 0.53f, 0.47f), 0.15f);
            art.Dirt = Lit("Dirt", lit, new Color(0.42f, 0.34f, 0.24f), 0.05f);
            art.Gravel = Lit("Gravel", lit, new Color(0.4f, 0.41f, 0.44f), 0.1f);
            art.Entity = Lit("Entity", lit, Color.white, 0.3f);
            art.Entity.EnableKeyword("_EMISSION");
            art.Entity.SetColor("_EmissionColor", Color.black);
            art.Entity.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            art.Steel = Lit("Steel", lit, new Color(0.62f, 0.65f, 0.7f), 0.7f);
            art.Steel.SetFloat("_Metallic", 0.8f);
            art.Dark = Lit("Dark", lit, new Color(0.1f, 0.1f, 0.12f), 0.4f);
            art.Trunk = Lit("Trunk", lit, new Color(0.34f, 0.24f, 0.16f), 0.05f);
            art.Leaves = Lit("Leaves", lit, new Color(0.2f, 0.42f, 0.2f), 0.05f);
            art.LeavesDark = Lit("LeavesDark", lit, new Color(0.15f, 0.33f, 0.2f), 0.05f);
            art.Rock = Lit("Rock", lit, new Color(0.44f, 0.45f, 0.48f), 0.2f);
            art.Wall = Lit("Wall", lit, new Color(0.78f, 0.7f, 0.56f), 0.1f);
            art.Roof = Lit("Roof", lit, new Color(0.55f, 0.24f, 0.18f), 0.15f);
            art.Stone = Lit("Stone", lit, new Color(0.6f, 0.6f, 0.62f), 0.25f);
            art.Glow = Emissive("Glow", lit, new Color(1f, 0.72f, 0.3f), 3.2f);
            art.Eye = Emissive("Eye", lit, new Color(1f, 0.3f, 0.2f), 2.4f);
            art.TargetRing = Transparent("TargetRing", unlit, ringTexture, new Color(1f, 0.32f, 0.24f, 0.95f), false);
            art.OwnerRing = Transparent("OwnerRing", unlit, ringTexture, new Color(0.45f, 1f, 0.5f, 0.75f), false);
            art.GhostRing = Transparent("GhostRing", unlit, ringTexture, new Color(0.3f, 0.85f, 1f, 0.9f), false);
            art.FxRing = Transparent("FxRing", unlit, softTexture, Color.white, true);
            art.Beam = Transparent("Beam", particles, null, Color.white, true);
            return art;
        }

        private static float Smooth(float edgeMin, float edgeMax, float value)
        {
            float t = Mathf.Clamp01((value - edgeMin) / (edgeMax - edgeMin));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateTexture(string textureName, int size, bool alpha, System.Func<int, int, Color> pixel)
        {
            string path = TextureFolder + "/" + textureName + ".png";
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, pixel(x, y));
                }
            }

            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = alpha;
            importer.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Lit(string materialName, Shader shader, Color color, float smoothness)
        {
            Material material = MaterialAsset(materialName, shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static Material Emissive(string materialName, Shader shader, Color color, float intensity)
        {
            Material material = Lit(materialName, shader, color, 0.4f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return material;
        }

        private static Material Transparent(string materialName, Shader shader, Texture2D texture, Color color, bool additive)
        {
            Material material = MaterialAsset(materialName, shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", color);

            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
            }

            return material;
        }

        #endregion
    }
}
