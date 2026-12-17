using System.IO;
using AutoShepherd;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AutoShepherdVegetationCatalogueBuilder
{
    private const string CataloguePath = "Assets/Settings/AutoShepherdVegetationCatalogue.asset";
    private const string ScenePath = "Assets/Scenes/Field Simulation.unity";

    [MenuItem("AutoShepherd/Refresh Vegetation Catalogue Assets")]
    public static void RefreshCatalogueAssets()
    {
        AutoShepherdVegetationCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AutoShepherdVegetationCatalogue>(CataloguePath);
        if (catalogue == null)
        {
            throw new System.InvalidOperationException($"Vegetation catalogue was not found at {CataloguePath}.");
        }

        catalogue.RefreshFromAssetFolders();
        EditorUtility.SetDirty(catalogue);
        AssetDatabase.SaveAssets();
        Debug.Log(
            $"[AutoShepherd][Environment][Vegetation] Catalogue refreshed: trees={catalogue.TreePrefabs.Length}, " +
            $"bushes={catalogue.BushPrefabs.Length}, grass={catalogue.GrassPrefabs.Length}, " +
            $"rocks={catalogue.RockPrefabs.Length}, litter={catalogue.LitterPrefabs.Length}.");
    }

    [MenuItem("AutoShepherd/Create Vegetation Placeholders and Catalogue")]
    public static void BuildForActiveScene()
    {
        EnsureFolder("Assets/Trees");
        EnsureFolder("Assets/Bushes");
        EnsureFolder("Assets/Settings");
        EnsurePlaceholderMaterial("Assets/Materials/PlaceholderTreeBark.mat", new Color(0.29f, 0.2f, 0.12f));
        EnsurePlaceholderMaterial("Assets/Materials/PlaceholderTreeFoliage.mat", new Color(0.2f, 0.38f, 0.2f));
        EnsurePlaceholderPrefab("Assets/Trees/Placeholder Tree.prefab", true);
        EnsurePlaceholderPrefab("Assets/Bushes/Placeholder Bush.prefab", false);

        AutoShepherdVegetationCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AutoShepherdVegetationCatalogue>(CataloguePath);
        if (catalogue == null)
        {
            catalogue = ScriptableObject.CreateInstance<AutoShepherdVegetationCatalogue>();
            AssetDatabase.CreateAsset(catalogue, CataloguePath);
        }
        catalogue.RefreshFromAssetFolders();
        EditorUtility.SetDirty(catalogue);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        FenceManager fenceManager = Object.FindFirstObjectByType<FenceManager>();
        if (fenceManager == null)
        {
            throw new System.InvalidOperationException("FenceManager was not found in Field Simulation.unity.");
        }

        AutoShepherdProceduralVegetation vegetation = fenceManager.GetComponent<AutoShepherdProceduralVegetation>();
        if (vegetation == null)
        {
            vegetation = Undo.AddComponent<AutoShepherdProceduralVegetation>(fenceManager.gameObject);
        }
        SerializedObject serializedVegetation = new SerializedObject(vegetation);
        serializedVegetation.FindProperty("catalogue").objectReferenceValue = catalogue;
        serializedVegetation.FindProperty("terrainColliderReference").objectReferenceValue = fenceManager.surfaceCollider;
        serializedVegetation.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(vegetation);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[AutoShepherd][Environment][Vegetation] Placeholder prefabs, catalogue and active scene wiring are ready.");
    }

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    private static void EnsurePlaceholderMaterial(string path, Color color)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
        {
            return;
        }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path), color = color, enableInstancing = true };
        AssetDatabase.CreateAsset(material, path);
    }

    private static void EnsurePlaceholderPrefab(string path, bool tree)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
        {
            return;
        }

        GameObject root = new GameObject(tree ? "PlaceholderTree" : "PlaceholderBush");
        if (tree)
        {
            AddPrimitive(root.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, 1.15f, 0f), new Vector3(0.32f, 1.15f, 0.32f), "Assets/Materials/PlaceholderTreeBark.mat");
            AddPrimitive(root.transform, "Canopy", PrimitiveType.Sphere, new Vector3(0f, 2.7f, 0f), new Vector3(2.2f, 2.4f, 2.2f), "Assets/Materials/PlaceholderTreeFoliage.mat");
        }
        else
        {
            AddPrimitive(root.transform, "Canopy", PrimitiveType.Sphere, new Vector3(0f, 0.55f, 0f), new Vector3(1.7f, 0.95f, 1.45f), "Assets/Materials/PlaceholderTreeFoliage.mat");
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    private static void AddPrimitive(Transform parent, string objectName, PrimitiveType type, Vector3 position, Vector3 scale, string materialPath)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        primitive.name = objectName;
        primitive.transform.SetParent(parent, false);
        primitive.transform.localPosition = position;
        primitive.transform.localScale = scale;
        Collider collider = primitive.GetComponent<Collider>();
        if (collider != null)
        {
            Object.DestroyImmediate(collider);
        }
        Renderer renderer = primitive.GetComponent<Renderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}