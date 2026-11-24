using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// Build a small scene for testing player movement and first-person controls.
public static class PlayerTestSetup
{
    // Audit enabled scene cameras so imported prop cameras cannot silently replace the player's view.
    [MenuItem("NeighbourhoodMart/Inspect Scene Cameras")]
    public static void InspectSceneCameras()
    {
        var report = new System.Text.StringBuilder();
        foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            report.AppendLine(camera.name + "; parent=" + (camera.transform.parent != null ? camera.transform.parent.name : "ROOT") + "; enabled=" + camera.enabled + "; active=" + camera.gameObject.activeInHierarchy + "; depth=" + camera.depth + "; position=" + camera.transform.position);
        }
        var enabled = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(camera => camera.enabled && camera.gameObject.activeInHierarchy).ToArray();
        report.AppendLine(enabled.Length == 1 && enabled[0] == Camera.main ? "PASS: only Main Camera renders the scene." : "FAIL: multiple scene cameras are enabled.");
        File.WriteAllText("Library/SceneCameraAudit.txt", report.ToString());
    }

    // Save the same first-person eye position used at runtime, so the stopped Game preview matches.
    [MenuItem("NeighbourhoodMart/Align Camera To Player Eyes")]
    public static void AlignFirstPersonCamera()
    {
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        var camera = Camera.main;
        camera.GetComponent<CameraFollowTarget>().SetTarget(player.transform);
        EditorUtility.SetDirty(camera.transform);
        EditorUtility.SetDirty(camera);
        EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
        EditorSceneManager.SaveScene(camera.gameObject.scene);
        File.WriteAllText("Library/FirstPersonCameraAlignment.txt", "Saved camera position: " + camera.transform.position.ToString("F3") + "; player position: " + player.transform.position.ToString("F3") + "\n");
    }

    // Create the test scene, configure the player and camera, and save the scene.
    [MenuItem("Aislehaven/Set Up Player Movement Test")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Textures/Player");
        Directory.CreateDirectory("Assets/Materials/Player");
        Directory.CreateDirectory("Assets/Materials/Environment");
        AssetDatabase.Refresh();
        Move("Assets/Models/Player/Textures/peopleColors.png", "Assets/Textures/Player/peopleColors.png");
        Move("Assets/Models/Player/Shopkeeper.mat", "Assets/Materials/Player/Shopkeeper.mat");
        StageUtility.GoToMainStage();
        const string prefabPath = "Assets/Prefabs/Player/Shopkeeper.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var capsule = prefab.GetComponent<CharacterController>();
            if (capsule == null)
            {
                capsule = prefab.AddComponent<CharacterController>();
            }
            capsule.height = 1.8f;
            capsule.radius = .28f;
            capsule.center = Vector3.up * .9f;
            capsule.stepOffset = .25f;
            capsule.skinWidth = .03f;
            var playerInput = prefab.GetComponent<PlayerInput>();
            if (playerInput == null)
            {
                playerInput = prefab.AddComponent<PlayerInput>();
            }
            playerInput.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            playerInput.defaultActionMap = "Player";
            playerInput.notificationBehavior = PlayerNotifications.InvokeUnityEvents;
            if (prefab.GetComponent<PlayerController>() == null)
            {
                prefab.AddComponent<PlayerController>();
            }
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
        StageUtility.GoToMainStage();
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/MainGame.unity")
        {
            if (scene.isDirty)
            {
                throw new InvalidOperationException("Save the current scene before setting up MainGame.");
            }
            scene = EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
        }
        var floorMaterial = Material("Floor", new Color(.30f, .38f, .39f));
        var wallMaterial = Material("Boundary", new Color(.48f, .55f, .54f));
        if (GameObject.Find("Test Floor") == null)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Test Floor";
            floor.transform.position = new Vector3(0, -.25f, 0);
            floor.transform.localScale = new Vector3(20, .5f, 20);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var boundaries = new GameObject("Test Boundaries");
            foreach (var data in new[]
            {
                (new Vector3(0, .5f, 10), new Vector3(20, 1, .3f)),
                (new Vector3(0, .5f, -10), new Vector3(20, 1, .3f)),
                (new Vector3(10, .5f, 0), new Vector3(.3f, 1, 20)),
                (new Vector3(-10, .5f, 0), new Vector3(.3f, 1, 20))
            })
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Boundary";
                wall.transform.SetParent(boundaries.transform);
                wall.transform.position = data.Item1;
                wall.transform.localScale = data.Item2;
                wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
            }
        }
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (player == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
            instance.name = "Player";
            instance.transform.position = new Vector3(0, .05f, 0);
            player = instance.GetComponent<PlayerController>();
        }
        var camera = Camera.main;
        if (camera == null)
        {
            camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        }
        camera.tag = "MainCamera";
        camera.fieldOfView = 55;
        var follow = camera.GetComponent<CameraFollowTarget>();
        if (follow == null)
        {
            follow = camera.gameObject.AddComponent<CameraFollowTarget>();
        }
        follow.SetTarget(player.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(player);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player.gameObject;
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.Frame(new Bounds(player.transform.position + Vector3.up, Vector3.one * 5), false);
        }
    }

    // Move the source asset into the test project folder if it still exists.
    static void Move(string from, string to)
    {
        if (AssetDatabase.LoadMainAssetAtPath(from) == null)
        {
            return;
        }
        var error = AssetDatabase.MoveAsset(from, to);
        if (!string.IsNullOrEmpty(error))
        {
            throw new InvalidOperationException(error);
        }
    }

    // Load or create a colored material for the test geometry.
    static Material Material(string name, Color color)
    {
        string path = "Assets/Materials/Environment/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = name, color = color
        };
        material.SetFloat("_Smoothness", .1f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
