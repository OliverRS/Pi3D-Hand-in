using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SetupPlayableCharacter
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ModelPath = "Assets/playerCharacter/source/karin.fbx";
    private const string PrefabPath = "Assets/Prefabs/Player.prefab";
    private const string MaterialPath = "Assets/Materials/PlayableGround.mat";
    private const string AnimatorPath = "Assets/Animations/Player.controller";

    [MenuItem("Tools/Character/Set Up Playable Character")]
    public static void Build()
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Materials");
        EnsureFolder("Assets/Animations");

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
            throw new FileNotFoundException("Could not load the Karin character model.", ModelPath);

        ConfigureAnimationImport();
        model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        string scenePath = scene.path;
        GameObject previousPlayer = GameObject.Find("Player");
        if (previousPlayer != null)
            Object.DestroyImmediate(previousPlayer);
        GameObject previousGround = GameObject.Find("Ground");
        if (previousGround != null)
            Object.DestroyImmediate(previousGround);

        Vector3 spawnPosition = FindSpawnPosition();
        GameObject playerRoot = new GameObject("Player");
        playerRoot.transform.position = new Vector3(0f, 0.05f, 0f);

        GameObject character = (GameObject)PrefabUtility.InstantiatePrefab(model);
        character.name = "Karin";
        character.transform.SetParent(playerRoot.transform, false);

        Bounds modelBounds = CalculateBounds(character);
        float scale = modelBounds.size.y > 0.001f ? 1.72f / modelBounds.size.y : 1f;
        character.transform.localScale = Vector3.one * scale;
        modelBounds = CalculateBounds(character);
        character.transform.localPosition = new Vector3(
            0f,
            playerRoot.transform.position.y - modelBounds.min.y,
            0f);

        float characterHeight = Mathf.Clamp(modelBounds.size.y, 1.2f, 2.2f);
        CharacterController collider = playerRoot.AddComponent<CharacterController>();
        collider.height = characterHeight;
        collider.radius = Mathf.Clamp(characterHeight * 0.18f, 0.22f, 0.34f);
        collider.center = Vector3.up * (characterHeight * 0.5f);
        collider.stepOffset = Mathf.Min(0.32f, characterHeight * 0.2f);
        collider.slopeLimit = 50f;
        collider.skinWidth = 0.04f;
        collider.minMoveDistance = 0f;

        Animator animator = character.GetComponent<Animator>();
        if (animator == null)
            animator = character.AddComponent<Animator>();
        animator.avatar = FindAvatar(model);
        animator.applyRootMotion = false;
        animator.runtimeAnimatorController = CreateAnimationController(model);

        ThirdPersonPlayerController playerController = playerRoot.AddComponent<ThirdPersonPlayerController>();
        SerializedObject playerSettings = new SerializedObject(playerController);
        playerSettings.FindProperty("animator").objectReferenceValue = animator;
        playerSettings.ApplyModifiedPropertiesWithoutUndo();

        if (Object.FindAnyObjectByType<Terrain>() == null)
        {
            Material groundMaterial = CreateGroundMaterial();
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        }

        GameObject cameraObject = GameObject.FindGameObjectWithTag("MainCamera");
        if (cameraObject == null)
        {
            cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
        }
        ThirdPersonOrbitCamera orbitCamera = cameraObject.GetComponent<ThirdPersonOrbitCamera>();
        if (orbitCamera == null)
            orbitCamera = cameraObject.AddComponent<ThirdPersonOrbitCamera>();

        PrefabUtility.SaveAsPrefabAsset(playerRoot, PrefabPath);
        Object.DestroyImmediate(playerRoot);
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject scenePlayer = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
        scenePlayer.transform.position = spawnPosition;

        SerializedObject cameraSettings = new SerializedObject(orbitCamera);
        cameraSettings.FindProperty("target").objectReferenceValue = scenePlayer.transform;
        cameraSettings.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject scenePlayerSettings = new SerializedObject(scenePlayer.GetComponent<ThirdPersonPlayerController>());
        scenePlayerSettings.FindProperty("cameraTransform").objectReferenceValue = cameraObject.transform;
        scenePlayerSettings.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scenePath);
        SetStartupScene(scenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Playable Karin character, controls, and third person camera are ready in " + scenePath);
    }

    private static void ConfigureAnimationImport()
    {
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
            return;

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        if (clips.Length == 0)
            return;

        bool changed = false;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            if (!clip.loopTime)
            {
                clip.loopTime = true;
                changed = true;
            }
        }

        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static AnimatorController CreateAnimationController(GameObject model)
    {
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__", System.StringComparison.Ordinal))
            .ToArray();
        AnimationClip idleClip = clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("idle"));
        AnimationClip moveClip = clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("run"))
            ?? clips.FirstOrDefault(clip => clip.name.ToLowerInvariant().Contains("walk"));

        if (moveClip == null)
        {
            Debug.Log("No walk or run animation was imported with the Karin model; movement will use the model pose.");
            return null;
        }

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath) != null)
            AssetDatabase.DeleteAsset(AnimatorPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
        controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        if (idleClip != null)
        {
            AnimatorState idle = machine.AddState("Idle", new Vector3(250f, 80f, 0f));
            idle.motion = idleClip;
            AnimatorState move = machine.AddState("Run", new Vector3(500f, 80f, 0f));
            move.motion = moveClip;
            machine.defaultState = idle;

            AnimatorStateTransition startMoving = idle.AddTransition(move);
            startMoving.hasExitTime = false;
            startMoving.duration = 0.12f;
            startMoving.AddCondition(AnimatorConditionMode.Greater, 0.05f, "MoveSpeed");

            AnimatorStateTransition stopMoving = move.AddTransition(idle);
            stopMoving.hasExitTime = false;
            stopMoving.duration = 0.16f;
            stopMoving.AddCondition(AnimatorConditionMode.Less, 0.05f, "MoveSpeed");
        }
        else
        {
            AnimatorState move = machine.AddState("Run", new Vector3(350f, 80f, 0f));
            move.motion = moveClip;
            machine.defaultState = move;
        }

        return controller;
    }

    private static Avatar FindAvatar(GameObject model)
    {
        Animator sourceAnimator = model.GetComponentInChildren<Animator>();
        if (sourceAnimator != null && sourceAnimator.avatar != null)
            return sourceAnimator.avatar;

        return AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(root.transform.position + Vector3.up, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static Vector3 FindSpawnPosition()
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
            return new Vector3(0f, 0.05f, 0f);

        Vector3 terrainPosition = terrain.transform.position;
        Vector3 terrainSize = terrain.terrainData.size;
        float x = terrainSize.x * 0.5f;
        float z = terrainSize.z * 0.5f;
        float y = terrain.terrainData.GetInterpolatedHeight(0.5f, 0.5f) + terrainPosition.y;
        return new Vector3(terrainPosition.x + x, y + 0.05f, terrainPosition.z + z);
    }

    private static void SetStartupScene(string scenePath)
    {
        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        EditorBuildSettingsScene startup = current.FirstOrDefault(scene => scene.path == scenePath);
        if (startup == null)
            startup = new EditorBuildSettingsScene(scenePath, true);
        startup.enabled = true;

        EditorBuildSettings.scenes = new[] { startup }
            .Concat(current.Where(scene => scene.path != scenePath))
            .ToArray();
    }

    private static Material CreateGroundMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", new Color(0.28f, 0.31f, 0.27f));
        else if (material.HasProperty("_Color"))
            material.color = new Color(0.28f, 0.31f, 0.27f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        AssetDatabase.CreateFolder(parent, name);
    }
}
