using UnityEditor;
using UnityEngine;
using Game.Runtime;

/// <summary>
/// Vagon FBX modellerini mevcut prefab'lara "Model" alt nesnesi olarak bağlayan tek seferlik editör aracı.
/// Katman: yalnızca editör (Assembly-CSharp-Editor). Tekrar çalıştırmak güvenlidir. O(p × r).
/// </summary>
public static class WagonModelSetup
{
    private const string Root = "Assets/_Project/";

    private static readonly string[] Prefabs =
        { "Ship_Hull", "Module_Cargo", "Module_Passenger", "Module_Freight", "Module_Turret", "Module_Thruster", "Module_FuelCryo" };

    private static readonly string[] Models =
        { "Hull", "BioCargo", "Passenger", "Freight", "Turret", "Thruster", "FuelCryo" };

    private static void InstallStationMaterials()
    {
        EnsureStationMaterial("Mat_Station_Blue", new Color(0.19f, 0.51f, 0.77f));
        EnsureStationMaterial("Mat_Station_Bronze", new Color(0.53f, 0.45f, 0.38f));
        EnsureStationMaterial("Mat_Station_DarkHull", new Color(0.37f, 0.31f, 0.27f));
        EnsureStationMaterial("Mat_Station_RedGlow", new Color(1f, 0.15f, 0.15f));
        EnsureStationMaterial("Mat_Station_TealGlow", new Color(0.25f, 0.95f, 0.83f));
        EnsureStationMaterial("Mat_Station_Bio", new Color(0.22f, 0.65f, 0.58f));

        foreach (string station in new[] { "Station_Dock", "Station_Depot", "Station_BioDome", "Station_Fuel", "Station_Outpost", "Station_Repair" })
        {
            string path = Root + "Resources/Stations/" + station + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[WagonModelSetup] Eksik istasyon modeli: " + path);
                continue;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "Materials" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), material);
            }

            importer.SaveAndReimport();
        }
    }

    private static void EnsureStationMaterial(string name, Color color)
    {
        string path = Root + "Materials/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
        {
            return;
        }

        var source = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/Mat_Panel_WarmGrey.mat");
        var material = new Material(source);
        material.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(material, path);
    }

    /// <summary>Rota haritası için ışıktan etkilenmeyen materyalleri oluşturur ve modele bağlar.</summary>
    private static void InstallRouteMapMaterials()
    {
        const string folder = Root + "Resources/RouteMap";
        var importer = AssetImporter.GetAtPath(folder + "/RouteMap.fbx") as ModelImporter;
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (importer == null || unlit == null)
        {
            Debug.LogError("[WagonModelSetup] Rota haritası modeli veya Unlit shader bulunamadı.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(folder + "/Materials"))
        {
            AssetDatabase.CreateFolder(folder, "Materials");
        }

        var colors = new (string name, Color color)[]
        {
            ("RM_Base", new Color(0.086f, 0.123f, 0.160f)),
            ("RM_Cyan", new Color(0.485f, 0.906f, 1.000f)),
            ("RM_Faint", new Color(0.313f, 0.461f, 0.537f)),
            ("RM_Holo", new Color(0.701f, 0.865f, 0.955f)),
            ("RM_HoloDark", new Color(0.313f, 0.485f, 0.584f)),
            ("RM_HoloSide", new Color(0.535f, 0.662f, 0.732f)),
            ("RM_Line", new Color(0.437f, 0.618f, 0.701f)),
            ("RM_Panel", new Color(0.152f, 0.287f, 0.355f)),
            ("RM_Risk", new Color(1.000f, 0.112f, 0.128f)),
            ("RM_Safe", new Color(0.152f, 0.931f, 0.735f)),
            ("RM_Terrain", new Color(0.132f, 0.312f, 0.380f)),
            ("RM_Tile", new Color(0.123f, 0.168f, 0.209f)),
            ("RM_White", new Color(0.931f, 0.978f, 1.000f)),
        };

        foreach ((string name, Color color) in colors)
        {
            string path = folder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(unlit);
                material.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(material, path);
            }

            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
        }

        importer.SaveAndReimport();
    }

    /// <summary>Menüden çalışır: modelleri bağlar, ortak materyalleri ve durum paletini atar.</summary>
    [MenuItem("Last Lifeline/Vagon Modellerini Kur")]
    public static void Install()
    {
        AssetDatabase.Refresh();
        var palette = AssetDatabase.LoadAssetAtPath<VisualPaletteConfig>(Root + "Data/VisualPalette.asset");
        int done = 0;

        for (int i = 0; i < Prefabs.Length; i++)
        {
            string prefabPath = Root + "Prefabs/" + Prefabs[i] + ".prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Models/Wagon_" + Models[i] + ".fbx");
            if (model == null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogError($"[WagonModelSetup] Eksik dosya: {Prefabs[i]} / Wagon_{Models[i]}.fbx");
                continue;
            }

            GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            Transform old = prefab.transform.Find("Model");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            // Eski küp görselleri gizlenir (collider'lar kalır)
            foreach (MeshRenderer cube in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                cube.enabled = false;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, prefab.transform);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;

            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] == null)
                    {
                        continue;
                    }

                    string sourceName = materials[m].name;
                    var shared = AssetDatabase.LoadAssetAtPath<Material>(
                        Root + "Materials/Wagons/" + sourceName.Replace("Mat_", "Wagon_") + ".mat");
                    if (shared == null)
                    {
                        shared = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/" + sourceName + ".mat");
                    }

                    if (shared != null)
                    {
                        materials[m] = shared;
                    }
                    else
                    {
                        Debug.LogWarning($"[WagonModelSetup] Ortak materyal yok: {materials[m].name}");
                    }
                }

                renderer.sharedMaterials = materials;
            }

            var view = prefab.GetComponent<ModuleView>();
            if (view != null && palette != null)
            {
                var serialized = new SerializedObject(view);
                serialized.FindProperty("visualPalette").objectReferenceValue = palette;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            PrefabUtility.UnloadPrefabContents(prefab);
            done++;
        }

        InstallStationMaterials();
        InstallRouteMapMaterials();
        AssetDatabase.SaveAssets();
        Debug.Log($"[WagonModelSetup] {done}/{Prefabs.Length} prefab'a model bağlandı.");
    }
}
