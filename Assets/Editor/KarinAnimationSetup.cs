using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class KarinAnimationSetup
{
    private const string ModelPath = "Assets/playerCharacter/animated/Karin_WalkRun.fbx";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string ControllerPath = "Assets/Animations/Karin_Locomotion.controller";
    private const float RunThreshold = 2f;

    [MenuItem("Tools/Character/Build Karin Walk and Run")]
    public static void Build()
    {
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"Karin animation setup: model not imported at {ModelPath}.");
            return;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.optimizeGameObjects = false;
        ModelImporterClipAnimation[] clipsToImport = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clipsToImport)
        {
            clip.loopTime = true;
            clip.loopPose = true;
        }
        importer.clipAnimations = clipsToImport;
        importer.SaveAndReimport();

        AnimationClip[] animationClips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => clip.length > 0.01f)
            .ToArray();
        AnimationClip idle = FindClip(animationClips, "Idle_Pockets");
        AnimationClip walk = FindClip(animationClips, "Walk_Pockets");
        AnimationClip run = FindClip(animationClips, "Run_Pockets");
        if (idle == null || walk == null || run == null)
        {
            Debug.LogError("Karin animation setup: expected Idle_Pockets, Walk_Pockets, and Run_Pockets clips. Imported clips: " +
                           string.Join(", ", animationClips.Select(clip => clip.name)));
            return;
        }

        AnimatorController controller = CreateController(idle, walk, run);
        ReplacePlayerModel(controller);
        AssetDatabase.SaveAssets();

        if (SceneManager.GetActiveScene().isLoaded)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        Debug.Log("Karin walk/run setup complete. MoveSpeed 0 plays the pocket idle, 1 plays the walk, and Shift plays the run.");
    }

    private static AnimationClip FindClip(AnimationClip[] clips, string namePart)
    {
        return clips.FirstOrDefault(clip => clip.name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static AnimatorController CreateController(AnimationClip idle, AnimationClip walk, AnimationClip run)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        for (int i = controller.parameters.Length - 1; i >= 0; i--)
            controller.RemoveParameter(i);
        controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);

        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorStateMachine stateMachine = layers[0].stateMachine;
        foreach (ChildAnimatorState child in stateMachine.states.ToArray())
            stateMachine.RemoveState(child.state);

        BlendTree blendTree = new BlendTree
        {
            name = "Hands in Pockets Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "MoveSpeed",
            useAutomaticThresholds = false,
            minThreshold = 0f,
            maxThreshold = RunThreshold
        };
        AssetDatabase.AddObjectToAsset(blendTree, controller);
        blendTree.AddChild(idle, 0f);
        blendTree.AddChild(walk, 1f);
        blendTree.AddChild(run, RunThreshold);

        AnimatorState locomotion = stateMachine.AddState("Hands in Pockets Locomotion");
        locomotion.motion = blendTree;
        stateMachine.defaultState = locomotion;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void ReplacePlayerModel(AnimatorController controller)
    {
        GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            Transform oldModel = playerRoot.transform.Find("Karin");
            Vector3 localPosition = oldModel != null ? oldModel.localPosition : Vector3.zero;
            Quaternion localRotation = oldModel != null ? oldModel.localRotation : Quaternion.identity;
            Vector3 localScale = oldModel != null ? oldModel.localScale : Vector3.one;

            if (oldModel != null)
                UnityEngine.Object.DestroyImmediate(oldModel.gameObject);

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null)
                throw new InvalidOperationException($"Could not load rigged model at {ModelPath}.");

            GameObject newModel = PrefabUtility.InstantiatePrefab(modelAsset, playerRoot.transform) as GameObject;
            if (newModel == null)
                throw new InvalidOperationException("Could not instantiate the rigged Karin model into the Player prefab.");
            newModel.name = "Karin";
            newModel.transform.localPosition = localPosition;
            newModel.transform.localRotation = localRotation;
            newModel.transform.localScale = localScale;

            Animator animator = newModel.GetComponentInChildren<Animator>(true);
            if (animator == null)
                animator = newModel.AddComponent<Animator>();

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar != null)
                animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            ThirdPersonPlayerController movement = playerRoot.GetComponent<ThirdPersonPlayerController>();
            if (movement != null)
            {
                SerializedObject serializedMovement = new SerializedObject(movement);
                SerializedProperty animatorProperty = serializedMovement.FindProperty("animator");
                if (animatorProperty != null)
                {
                    animatorProperty.objectReferenceValue = animator;
                    serializedMovement.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(playerRoot);
        }
    }
}
