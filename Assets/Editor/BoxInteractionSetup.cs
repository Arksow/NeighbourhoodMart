using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Explicit editor command: configure shared prefabs and the current test scene.
public static class BoxInteractionSetup
{
    // Update the prefabs and scene used to check first-person box interaction.
    [MenuItem("NeighbourhoodMart/Set Up Box Interaction And Crosshair")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Exit Play Mode before setup.");
        }
        ConfigureBox();
        ConfigurePlayer();
        PlayerBoxAnimationSetup.Apply();
        ConfigureCrosshair();
        AlignLooseBox();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        File.WriteAllText("Library/BoxInteractionSetup.txt", "PASS: delivery box physics, PlayerInteraction and centred dot configured.\n");
    }

    // Place the loose demonstration carton on the floor before physics starts.
    static void AlignLooseBox()
    {
        GameObject demo = GameObject.Find("Box Animation Test");
        GameObject floor = GameObject.Find("Test Floor");
        if (demo == null || floor == null)
        {
            return;
        }
        // Existing scene instances may retain the previous authored scale override.
        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(demo);
        demo.transform.localScale = source.transform.localScale;
        Physics.SyncTransforms();
        BoxCollider collider = demo.GetComponent<BoxCollider>();
        Collider floorCollider = floor.GetComponent<Collider>();
        demo.transform.position += Vector3.up * (floorCollider.bounds.max.y + .003f - collider.bounds.min.y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(demo.transform);
    }

    // The original closed mesh defines a stable collider independent of flap animation.
    static void ConfigureBox()
    {
        const string path = "Assets/Prefabs/Props/DeliveryBox/DeliveryBox.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            BoxCollider collider = root.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = root.AddComponent<BoxCollider>();
            }
            MeshFilter source = root.GetComponent<MeshFilter>();
            collider.center = source.sharedMesh.bounds.center;
            collider.size = source.sharedMesh.bounds.size;
            collider.contactOffset = .001f;
            Rigidbody body = root.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = root.AddComponent<Rigidbody>();
            }
            body.mass = 1f;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (root.GetComponent<BoxAnimation>() == null)
            {
                root.AddComponent<BoxAnimation>();
            }
            if (root.GetComponent<PickableBox>() == null)
            {
                root.AddComponent<PickableBox>();
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Preserve existing movement, first-person camera and PlayerInput configuration.
    static void ConfigurePlayer()
    {
        const string path = "Assets/Prefabs/Player/Shopkeeper.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.GetComponent<PlayerInteraction>() == null)
            {
                root.AddComponent<PlayerInteraction>();
            }
            if (root.GetComponent<GameplayCursor>() == null)
            {
                root.AddComponent<GameplayCursor>();
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Unity's built-in circular sprite avoids an additional downloaded asset dependency.
    static void ConfigureCrosshair()
    {
        GameObject hud = GameObject.Find("Player HUD");
        if (hud == null)
        {
            hud = new GameObject("Player HUD", typeof(Canvas), typeof(CanvasScaler));
        }
        Canvas canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        Transform existing = hud.transform.Find("Crosshair Dot");
        GameObject dot = existing != null ? existing.gameObject : new GameObject("Crosshair Dot", typeof(RectTransform), typeof(Image));
        dot.transform.SetParent(hud.transform, false);
        RectTransform rect = dot.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(5f, 5f);
        Image image = dot.GetComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        image.color = Color.white;
        image.raycastTarget = false;
    }
}
