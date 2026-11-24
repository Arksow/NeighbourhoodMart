using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds transform animations from the existing carton flaps while preserving the source model.
public static class DeliveryBoxAnimationSetup
{
    const string Folder = "Assets/Animations/Props/DeliveryBox";
    const string PrefabPath = "Assets/Prefabs/Props/DeliveryBox/DeliveryBox.prefab";
    static readonly string[] FlapNames =
    {
        "OuterFront", "OuterBack", "InnerLeft", "InnerRight"
    };

    // Build the carton visuals, animation clips and controller, then save the configured prefab.
    [MenuItem("NeighbourhoodMart/Set Up Delivery Box Animation")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Exit Play Mode before configuring box animation.");
        }
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var previous = root.transform.Find("AnimatedVisual");
            if (previous != null)
            {
                UnityEngine.Object.DestroyImmediate(previous.gameObject);
            }
            var original = root.GetComponentsInChildren<MeshRenderer>(true).Single();
            Bounds originalBounds = original.bounds;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/DeliveryBox/DeliveryBoxAnimated.fbx");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = "AnimatedVisual";
            // Preserve the imported model's world axes despite the old prefab root's FBX rotation/scale.
            visual.transform.rotation = model.transform.rotation;
            Vector3 scale = root.transform.lossyScale;
            visual.transform.localScale = new Vector3(model.transform.localScale.x / scale.x, model.transform.localScale.y / scale.y, model.transform.localScale.z / scale.z);
            Bounds bounds = BoundsOf(visual);
            visual.transform.localScale *= originalBounds.size.x / bounds.size.x;
            bounds = BoundsOf(visual);
            visual.transform.position += BottomCenter(originalBounds) - BottomCenter(bounds);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Props/DeliveryBox/Lit.mat");
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = material;
            }
            // The animated body and flaps replace this static visual; keep it as a source reference.
            original.enabled = false;
            var animator = root.GetComponent<Animator>();
            if (animator == null)
            {
                animator = root.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = BuildController(root, visual);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (root.GetComponent<BoxAnimation>() == null)
            {
                root.AddComponent<BoxAnimation>();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        AddTestBox();
    }

    // Four states finish each fold sequence before processing a queued reverse request.
    static AnimatorController BuildController(GameObject root, GameObject visual)
    {
        string path = Folder + "/DeliveryBox.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        }
        var machine = controller.layers[0].stateMachine;
        foreach (var state in machine.states)
        {
            machine.RemoveState(state.state);
        }
        controller.parameters = new[]
        {
            new AnimatorControllerParameter
            {
                name = "IsOpen", type = AnimatorControllerParameterType.Bool
            }
        };
        var closed = machine.AddState("Closed");
        var opening = machine.AddState("Opening");
        var opened = machine.AddState("Open");
        var closing = machine.AddState("Closing");
        closed.motion = CreateClip(root, visual, "ClosedPose", false, true);
        opening.motion = CreateClip(root, visual, "OpenBox", true, false);
        opened.motion = CreateClip(root, visual, "OpenPose", true, true);
        closing.motion = CreateClip(root, visual, "CloseBox", false, false);
        machine.defaultState = closed;
        Transition(closed, opening, false, AnimatorConditionMode.If);
        Transition(opening, opened, true, AnimatorConditionMode.If);
        Transition(opened, closing, false, AnimatorConditionMode.IfNot);
        Transition(closing, closed, true, AnimatorConditionMode.IfNot);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    // Outer flaps clear the opening before inner flaps unfold; closing reverses that order.
    static AnimationClip CreateClip(GameObject root, GameObject visual, string name, bool open, bool pose)
    {
        string path = Folder + "/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.ClearCurves();
        clip.name = name;
        clip.frameRate = 30f;
        Bounds bodyBounds = BoundsOf(visual);
        foreach (string flapName in FlapNames)
        {
            var flap = visual.GetComponentsInChildren<Transform>().First(child => child.name == flapName);
            Vector3 axis = flapName.StartsWith("Outer") ? Vector3.right : Vector3.forward;
            Vector3 inward = bodyBounds.center - flap.position;
            inward.y = 0;
            float sign = Mathf.Sign(Vector3.Cross(axis, inward).y);
            Vector3 localAxis = flap.parent.InverseTransformDirection(axis).normalized;
            Quaternion closed = flap.localRotation;
            var curves = new[]
            {
                new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve()
            };
            int frames = pose ? 1 : 24;
            for (int frame = 0; frame <= frames; frame++)
            {
                float time = frame / 30f;
                bool first = open == flapName.StartsWith("Outer");
                float fraction = pose ? 1f : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(first ? 0f : .3f, first ? .5f : .8f, time));
                float amount = open ? fraction : 1f - fraction;
                Quaternion rotation = Quaternion.AngleAxis(110f * sign * amount, localAxis) * closed;
                curves[0].AddKey(time, rotation.x);
                curves[1].AddKey(time, rotation.y);
                curves[2].AddKey(time, rotation.z);
                curves[3].AddKey(time, rotation.w);
            }
            string binding = AnimationUtility.CalculateTransformPath(flap, root.transform);
            string[] channels =
            {
                "x", "y", "z", "w"
            };
            for (int i = 0; i < channels.Length; i++)
            {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(binding, typeof(Transform), "m_LocalRotation." + channels[i]), curves[i]);
            }
        }
        clip.EnsureQuaternionContinuity();
        EditorUtility.SetDirty(clip);
        return clip;
    }

    // Boolean transitions start a sequence, while exit-time transitions wait for it to finish.
    static void Transition(AnimatorState from, AnimatorState to, bool wait, AnimatorConditionMode condition)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = wait;
        transition.exitTime = 1f;
        transition.duration = 0;
        if (!wait)
        {
            transition.AddCondition(condition, 0, "IsOpen");
        }
    }

    // Put a loose test carton beside the player so opening it does not intersect stocked cartons.
    static void AddTestBox()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/MainGame.unity");
        if (!scene.isLoaded)
        {
            return;
        }
        var test = scene.GetRootGameObjects().FirstOrDefault(item => item.name == "Box Animation Test");
        if (test == null)
        {
            test = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            test.name = "Box Animation Test";
            test.transform.position = new Vector3(-.8f, 0, .9f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(test.transform);
            Undo.RegisterCreatedObjectUndo(test, "Add Box Animation Test");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Selection.activeGameObject = test;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(BoundsOf(test).center, Quaternion.Euler(30, -30, 0), .5f, false, true);
        }
    }

    // Exercise actual Animator playback in Play Mode, including sequencing and queued reversal.
    [MenuItem("NeighbourhoodMart/Verify Delivery Box Animation")]
    public static void Verify()
    {
        if (!EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Enter Play Mode before verifying animation playback.");
        }
        var box = GameObject.Find("Box Animation Test").GetComponent<BoxAnimation>();
        var animator = box.GetComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        box.Close();
        animator.Rebind();
        animator.Update(0);
        var flaps = FlapNames.Select(name => box.GetComponentsInChildren<Transform>().First(child => child.name == name)).ToArray();
        var closed = flaps.Select(flap => flap.localRotation).ToArray();
        var hinges = flaps.Select(flap => flap.position).ToArray();
        var body = box.GetComponentsInChildren<Transform>().First(child => child.name == "Body");
        Vector3 bodyPosition = body.position;
        Quaternion bodyRotation = body.rotation;
        Bounds closedBounds = BoundsOf(box.gameObject);
        float expectedWidth = box.GetComponent<BoxCollider>().size.x * box.transform.lossyScale.x;
        Require(Mathf.Abs(closedBounds.size.x - expectedWidth) < .002f, "closed visual matches resized box collider width");
        box.Open();
        Advance(animator, .2f);
        Require(Quaternion.Angle(closed[0], flaps[0].localRotation) > 5f, "outer flaps start opening first");
        Require(Quaternion.Angle(closed[2], flaps[2].localRotation) < 1f, "inner flaps wait for outer flaps");
        Advance(animator, 1f);
        for (int i = 0; i < flaps.Length; i++)
        {
            Require(Mathf.Abs(Quaternion.Angle(closed[i], flaps[i].localRotation) - 110f) < 1f, "fully open flap " + FlapNames[i]);
            Require(Vector3.Distance(hinges[i], flaps[i].position) < .001f, "stationary hinge " + FlapNames[i]);
        }
        Require(Vector3.Distance(body.position, bodyPosition) < .001f && Quaternion.Angle(body.rotation, bodyRotation) < .1f, "box body stays still");
        box.Close();
        Advance(animator, .2f);
        Require(Quaternion.Angle(closed[2], flaps[2].localRotation) < 105f, "inner flaps close first");
        Require(Quaternion.Angle(closed[0], flaps[0].localRotation) > 109f, "outer flaps wait while closing");
        Advance(animator, 1f);
        for (int i = 0; i < flaps.Length; i++)
        {
            Require(Quaternion.Angle(closed[i], flaps[i].localRotation) < .2f, "closed pose restored " + FlapNames[i]);
        }
        box.Open();
        Advance(animator, .1f);
        box.Close();
        Advance(animator, 2f);
        Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Closed"), "rapid reverse request finishes safely");
        File.WriteAllText("Library/BoxAnimationVerification.txt", "PASS: actual Animator playback: outer-first opening, inner-first closing, all four flaps reach 110 degrees and return closed, hinges/body remain fixed, shelf-sized width retained, rapid reversal returns closed.\n");
        // Leave the loose demo open for visual inspection; stocked boxes remain closed.
        box.Open();
        Advance(animator, 1.2f);
        Selection.activeGameObject = box.gameObject;
    }

    // Advance the Animator in small fixed increments without changing global game time.
    static void Advance(Animator animator, float seconds)
    {
        int frames = Mathf.CeilToInt(seconds * 60f);
        for (int frame = 0; frame < frames; frame++)
        {
            animator.Update(1f / 60f);
        }
    }

    // Report the specific flap animation check that failed.
    static void Require(bool condition, string check)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Box animation verification failed: " + check);
        }
    }

    // Bounds use only enabled renderers, excluding the replaced static source visual.
    static Bounds BoundsOf(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled).ToArray();
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    // Get the center of the bottom face so replacement visuals stay aligned to the floor.
    static Vector3 BottomCenter(Bounds bounds)
    {
        return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
    }
}
