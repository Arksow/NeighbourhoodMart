using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
// Configures only this player's Mixamo assets; other model imports are untouched.
public static class PlayerAnimationSetup
{
    const string Model = "Assets/Models/Player/Shopkeeper.fbx";
    const string Output = "Assets/Animations/Player";
    static readonly string[] Paths =
    {
        Model, Output + "/Idle.fbx", Output + "/Jog.fbx", Output + "/CarryJog.fbx", Output + "/PickupShelf.fbx", Output + "/PickupFloor.fbx"
    };
    static readonly string[] Names =
    {
        "Walk", "Idle", "Jog", "CarryJog", "PickupShelf", "PickupFloor"
    };
    // Import the movement clips and configure the player animator.
    [MenuItem("Aislehaven/Set Up Player Animations")]
    public static void Setup()
    {
        AssetDatabase.Refresh();
        Configure(Model, "Walk", true, null);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            throw new InvalidOperationException("Shopkeeper Humanoid avatar is invalid. Check the Rig mapping.");
        }
        for (int i = 1; i < Paths.Length; i++)
        {
            Configure(Paths[i], Names[i], i < 4, avatar);
        }
        var clips = Paths.Select(ClipAt).ToArray();
        string controllerPath = Output + "/Player.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            var locomotion = machine.AddState("Locomotion");
            var blend = new BlendTree
            {
                name = "Idle Walk Jog", blendParameter = "Speed", useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blend, controller);
            blend.AddChild(clips[1], 0);
            blend.AddChild(clips[0], 1);
            blend.AddChild(clips[2], 2);
            locomotion.motion = blend;
            machine.defaultState = locomotion;
            foreach (int index in new[]
            {
                3
            })
            {
                var state = machine.AddState(Names[index]);
                state.motion = clips[index];
            }
        }
        var stateMachine = controller.layers[0].stateMachine;
        var locomotionState = stateMachine.states.First(item => item.state.name == "Locomotion").state;
        var locomotionTree = (BlendTree)locomotionState.motion;
        locomotionTree.children = new[]
        {
            new ChildMotion
            {
                motion = clips[1], threshold = 0, timeScale = 1
            },
            new ChildMotion
            {
                motion = clips[0], threshold = 1, timeScale = 1
            },
            new ChildMotion
            {
                motion = clips[2], threshold = 2, timeScale = 1
            }
        };
        foreach (int index in new[]
        {
            3
        })
        {
            stateMachine.states.First(item => item.state.name == Names[index]).state.motion = clips[index];
        }
        PlayerBoxAnimationSetup.ConfigureController(controller);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(locomotionTree);
        Directory.CreateDirectory("Assets/Prefabs/Player");
        string prefabPath = "Assets/Prefabs/Player/Shopkeeper.prefab";
        if (!File.Exists(prefabPath))
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            instance.name = "Shopkeeper";
            var animator = instance.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
        }
        AssetDatabase.Refresh();
        const string materialPath = "Assets/Materials/Player/Shopkeeper.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "Shopkeeper"
            };
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Player/peopleColors.png"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
            }
            prefab.GetComponent<Animator>().runtimeAnimatorController = controller;
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
        AssetDatabase.SaveAssets();
        Verify(clips, avatar);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    // Set the AnimationClip import options and share the avatar where appropriate.
    static void Configure(string path, string name, bool loop, Avatar source)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (importer == null)
        {
            throw new FileNotFoundException("Missing downloaded player FBX", path);
        }
        importer.preserveHierarchy = true;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = source == null ? ModelImporterAvatarSetup.CreateFromThisModel : ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = source;
        importer.importAnimation = true;
        importer.SaveAndReimport();
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.name = name;
            clip.loopTime = loop;
            clip.loopPose = loop;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    // Read the playable animation clip from its imported model asset.
    static AnimationClip ClipAt(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));
    }

    // Check that the configured player has the expected humanoid avatar and movement clips.
    static void Verify(AnimationClip[] clips, Avatar avatar)
    {
        var report = new StringBuilder("Player animation import verification\n");
        report.AppendLine($"Avatar valid: {avatar.isValid}; humanoid: {avatar.isHuman}");
        var test = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        test.hideFlags = HideFlags.HideAndDontSave;
        var animator = test.GetComponent<Animator>();
        animator.applyRootMotion = false;
        try
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            foreach (var clip in clips)
            {
                if (clip.isLooping != (Array.IndexOf(clips, clip) < 4))
                {
                    throw new InvalidOperationException("Unexpected loop setting: " + clip.name);
                }
                if (!clip.isHumanMotion || clip.length <= 0)
                {
                    throw new InvalidOperationException("Invalid clip: " + clip.name);
                }
                clip.SampleAnimation(test, 0);
                Vector3 firstHand = hand.position, firstFoot = foot.position;
                float motion = 0;
                foreach (float fraction in new[]
                {
                    .2f, .4f, .6f, .8f
                })
                {
                    clip.SampleAnimation(test, clip.length * fraction);
                    motion = Mathf.Max(motion, Vector3.Distance(hand.position, firstHand) + Vector3.Distance(foot.position, firstFoot));
                }
                if (motion < .001f)
                {
                    throw new InvalidOperationException("No sampled bone motion: " + clip.name);
                }
                report.AppendLine($"{clip.name}: {clip.length:F3}s; humanoid={clip.isHumanMotion}; loop={clip.isLooping}; sampled hand/foot motion={motion:F4}m");
            }
            report.AppendLine("PASS: all six clips sampled successfully on the imported character.");
            File.WriteAllText("Library/PlayerAnimationVerification.txt", report.ToString());
            Debug.Log(report.ToString());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(test);
        }
    }
}
