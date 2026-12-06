using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MapFogBoundaryBuilder
{
    private const string RootName = "Fog Boundary (Blocks Player)";
    private const string MaterialPath = "Assets/Materials/MapFogWall.mat";
    private const string ShaderName = "Custom/MapFogWall";

    [MenuItem("Tools/Build Map Fog Boundary")]
    public static void BuildFogBoundary()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("Map fog boundary: no Terrain with TerrainData was found in the open scene.");
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError("Map fog boundary: shader is still importing. Wait for Unity to finish importing, then run Tools > Build Map Fog Boundary again.");
            return;
        }

        Material material = GetOrCreateMaterial(shader);
        if (material == null)
            return;

        Transform existing = terrain.transform.Find(RootName);
        GameObject root;
        if (existing != null)
        {
            Undo.RegisterFullObjectHierarchyUndo(existing.gameObject, "Rebuild map fog boundary");
            root = existing.gameObject;
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(root.transform.GetChild(i).gameObject);
        }
        else
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Create map fog boundary");
            root.transform.SetParent(terrain.transform, false);
        }

        Vector3 terrainPosition = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;
        float wallHeight = Mathf.Max(terrainSize.y + 10f, 40f);
        float wallY = terrainPosition.y + wallHeight * 0.5f - 5f;
        float inset = 1.25f;
        float wallThickness = 1.5f;

        CreateWall(root.transform, "North Fog Wall", material,
            new Vector3(terrainPosition.x + terrainSize.x * 0.5f, wallY, terrainPosition.z + inset),
            new Vector3(terrainSize.x, wallHeight, wallThickness), 0f);
        CreateWall(root.transform, "South Fog Wall", material,
            new Vector3(terrainPosition.x + terrainSize.x * 0.5f, wallY, terrainPosition.z + terrainSize.z - inset),
            new Vector3(terrainSize.x, wallHeight, wallThickness), 0f);
        CreateWall(root.transform, "East Fog Wall", material,
            new Vector3(terrainPosition.x + terrainSize.x - inset, wallY, terrainPosition.z + terrainSize.z * 0.5f),
            new Vector3(terrainSize.z, wallHeight, wallThickness), 90f);
        CreateWall(root.transform, "West Fog Wall", material,
            new Vector3(terrainPosition.x + inset, wallY, terrainPosition.z + terrainSize.z * 0.5f),
            new Vector3(terrainSize.z, wallHeight, wallThickness), 90f);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log($"Created four dense fog walls around {terrain.terrainData.size.x:0} x {terrain.terrainData.size.z:0} terrain units. Each wall has a BoxCollider to block the player.");
    }

    private static Material GetOrCreateMaterial(Shader shader)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "Map Fog Wall" };
            material.SetColor("_FogColor", new Color(0.68f, 0.74f, 0.78f, 1f));
            material.SetFloat("_Opacity", 0.95f);
            material.SetFloat("_NoiseScale", 8f);
            material.SetFloat("_FlowSpeed", 0.025f);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }
        material.SetColor("_FogColor", new Color(0.68f, 0.74f, 0.78f, 1f));
        material.SetFloat("_Opacity", 0.95f);
        material.SetFloat("_NoiseScale", 8f);
        material.SetFloat("_FlowSpeed", 0.025f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();

        return material;
    }

    private static void CreateWall(Transform parent, string wallName, Material material,
        Vector3 position, Vector3 colliderSize, float yaw)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
        wall.name = wallName;
        Undo.RegisterCreatedObjectUndo(wall, "Create fog wall");
        wall.transform.SetParent(parent, true);
        wall.transform.position = position;
        wall.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        wall.transform.localScale = new Vector3(colliderSize.x, colliderSize.y, 1f);

        Collider[] generatedColliders = wall.GetComponents<Collider>();
        foreach (Collider generatedCollider in generatedColliders)
            Undo.DestroyObjectImmediate(generatedCollider);

        BoxCollider blocker = Undo.AddComponent<BoxCollider>(wall);
        blocker.size = new Vector3(1f, 1f, colliderSize.z);
        blocker.isTrigger = false;

        MeshRenderer renderer = wall.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
