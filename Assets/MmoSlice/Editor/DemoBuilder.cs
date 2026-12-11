using System.IO;
using System.Reflection;
using Unity.Netcode.Editor.Configuration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MmoSlice.EditorTools
{
    public static partial class DemoBuilder
    {
        #region State

        private const string Root = "Assets/MmoSlice/Demo";
        private const string ArtFolder = Root + "/Art";
        private const string TextureFolder = ArtFolder + "/Textures";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string DataFolder = Root + "/Data";
        private const string PrefabFolder = Root + "/Prefabs";
        private const string SettingsFolder = Root + "/Settings";
        private const string SceneFolder = Root + "/Scenes";
        private const string ScenePath = SceneFolder + "/World.unity";

        #endregion

        #region Public API

        [MenuItem("Tools/MMO Slice/Rebuild Demo Content")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(DataFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(SettingsFolder);
            EnsureFolder(SceneFolder);

            ConfigureProject();
            RenderingContent rendering = BuildRendering();
            ArtContent art = BuildArt();
            GameDatabase database = BuildData();
            PrefabContent prefabs = BuildPrefabs(database, art);
            BuildScene(scene, database, rendering, art, prefabs);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("MMO Slice demo rebuilt. Scene: " + ScenePath);
        }

        #endregion

        #region Private Methods

        private static void ConfigureProject()
        {
            NetcodeForGameObjectsProjectSettings netcodeSettings = NetcodeForGameObjectsProjectSettings.instance;

            if (netcodeSettings.GenerateDefaultNetworkPrefabs)
            {
                netcodeSettings.GenerateDefaultNetworkPrefabs = false;
                MethodInfo save = typeof(NetcodeForGameObjectsProjectSettings).GetMethod("SaveSettings", BindingFlags.Instance | BindingFlags.NonPublic);
                save?.Invoke(netcodeSettings, null);
            }

            if (File.Exists("Assets/DefaultNetworkPrefabs.asset"))
            {
                AssetDatabase.DeleteAsset("Assets/DefaultNetworkPrefabs.asset");
            }

            PlayerSettings.productName = "MMO Vertical Slice";
            PlayerSettings.runInBackground = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.forceSingleInstance = false;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static T Asset<T>(string folder, string assetName) where T : ScriptableObject
        {
            string path = folder + "/" + assetName + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Material MaterialAsset(string assetName, Shader shader)
        {
            string path = MaterialFolder + "/" + assetName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        #endregion
    }
}
