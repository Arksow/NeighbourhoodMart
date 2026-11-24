using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Connects the already imported Mixamo clips without replacing movement or input scripts.
public static class PlayerBoxAnimationSetup
{
    const string Folder = "Assets/Animations/Player/";

    // Update the player controller and bind the box animation component.
    [MenuItem("NeighbourhoodMart/Set Up Player Carry Animation")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Exit Play Mode before animation setup.");
        }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "Player.controller");
        ConfigureController(controller);
        const string path = "Assets/Prefabs/Player/Shopkeeper.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponent<PlayerBoxAnimation>() == null)
            {
                root.AddComponent<PlayerBoxAnimation>();
            }
            root.GetComponent<Animator>().runtimeAnimatorController = controller;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    // This also runs when the original animation importer is explicitly rebuilt.
    public static void ConfigureController(AnimatorController controller)
    {
        if (!controller.parameters.Any(parameter => parameter.name == "HoldingBox"))
        {
            controller.AddParameter("HoldingBox", AnimatorControllerParameterType.Bool);
        }
        var machine = controller.layers[0].stateMachine;
        var locomotion = machine.states.First(item => item.state.name == "Locomotion").state;
        var carry = machine.states.First(item => item.state.name == "CarryJog").state;
        // Reuse this generated tree when setup is run more than once.
        var tree = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller)).OfType<BlendTree>().FirstOrDefault(item => item.name == "Carry Locomotion");
        if (tree == null)
        {
            tree = new BlendTree();
            tree.name = "Carry Locomotion";
            AssetDatabase.AddObjectToAsset(tree, controller);
        }
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.children = new[]
        {
            new ChildMotion
            {
                motion = Clip("Idle"), threshold = 0f, timeScale = 1f
            },
            new ChildMotion
            {
                motion = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Player/Shopkeeper.fbx").OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__")), threshold = 1f, timeScale = 1f
            },
            new ChildMotion
            {
                motion = Clip("CarryJog"), threshold = 2f, timeScale = 1f
            }
        };
        carry.motion = tree;
        Connect(locomotion, carry, false, AnimatorConditionMode.If);
        Connect(carry, locomotion, false, AnimatorConditionMode.IfNot);
        // Remove the obsolete reaching states; picking up now enters carry immediately.
        foreach (var state in machine.states.Where(item => item.state.name == "PickupFloor" || item.state.name == "PickupShelf").ToArray())
        {
            machine.RemoveState(state.state);
        }
        var layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;
        ConfigureArmLayer(controller);
        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(controller);
    }

    // Existing transitions with the same destination are refreshed rather than duplicated.
    static void Connect(AnimatorState source, AnimatorState target, bool exitTime, AnimatorConditionMode condition)
    {
        foreach (var transition in source.transitions.Where(item => item.destinationState == target).ToArray())
        {
            source.RemoveTransition(transition);
        }
        var next = source.AddTransition(target);
        next.hasExitTime = exitTime;
        next.exitTime = 1f;
        next.hasFixedDuration = true;
        next.duration = .12f;
        next.AddCondition(condition, 0f, "HoldingBox");
    }

    // Sample a steady arm pose from CarryJog while leaving head and legs to the base layer.
    static void ConfigureArmLayer(AnimatorController controller)
    {
        const string posePath = Folder + "CarryPose.anim";
        var pose = AssetDatabase.LoadAssetAtPath<AnimationClip>(posePath);
        if (pose == null)
        {
            pose = new AnimationClip();
            AssetDatabase.CreateAsset(pose, posePath);
        }
        var source = Clip("CarryJog");
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            float value = AnimationUtility.GetEditorCurve(source, binding).Evaluate(source.length * .25f);
            AnimationUtility.SetEditorCurve(pose, binding, AnimationCurve.Constant(0f, 1f, value));
        }
        const string maskPath = Folder + "CarryArms.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, maskPath);
        }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK);
        }
        var layer = controller.layers.FirstOrDefault(item => item.name == "Carry Arms");
        if (layer == null)
        {
            controller.AddLayer("Carry Arms");
            layer = controller.layers.Last();
        }
        var state = layer.stateMachine.states.FirstOrDefault().state;
        if (state == null)
        {
            state = layer.stateMachine.AddState("Carry Pose");
        }
        state.motion = pose;
        layer.stateMachine.defaultState = state;
        layer.iKPass = true;
        layer.avatarMask = mask;
        layer.defaultWeight = 0f;
        var layers = controller.layers;
        layers[Array.FindIndex(layers, item => item.name == "Carry Arms")] = layer;
        controller.layers = layers;
        EditorUtility.SetDirty(mask);
        EditorUtility.SetDirty(pose);
    }

    // Load the named animation clip to use in the carry layer.
    static AnimationClip Clip(string name)
    {
        return AssetDatabase.LoadAllAssetsAtPath(Folder + name + ".fbx").OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));
    }
}
