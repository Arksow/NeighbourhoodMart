using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Exercises the actual interaction component with virtual input in Play Mode.
public static class BoxInteractionVerification
{
    // Exercise pickup, carrying and dropping, then restore the player and box after the checks.
    [MenuItem("NeighbourhoodMart/Verify Box Pickup And Crosshair")]
    public static void Run()
    {
        Require(EditorApplication.isPlaying, "Enter Play Mode first");
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerInteraction>();
        var box = GameObject.Find("Box Animation Test").GetComponent<PickableBox>();
        Camera camera = Camera.main;
        var follow = camera.GetComponent<CameraFollowTarget>();
        Vector3 cameraPosition = camera.transform.position;
        Quaternion cameraRotation = camera.transform.rotation;
        Vector3 boxPosition = box.transform.position;
        Quaternion boxRotation = box.transform.rotation;
        InputAction originalDrop = (InputAction)Field("drop").GetValue(player);
        InputAction original = (InputAction)Field("interact").GetValue(player);
        InputActionAsset asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        SimulationMode simulationMode = Physics.simulationMode;
        bool followEnabled = follow.enabled;
        try
        {
            follow.enabled = false;
            asset.devices = new InputDevice[]
            {
                keyboard, mouse
            };
            var action = asset.FindAction("Player/Interact", true);
            asset.Enable();
            Field("interact").SetValue(player, action);
            Field("drop").SetValue(player, asset.FindAction("Player/Drop", true));
            // Isolate the loose demo carton above a clear floor patch.
            box.transform.SetPositionAndRotation(new Vector3(-3f, .6f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            camera.transform.SetPositionAndRotation(new Vector3(-3f, .68f, -1f), Quaternion.identity);
            Physics.SyncTransforms();
            camera.transform.LookAt(box.GetComponent<BoxCollider>().bounds.center);
            Click(player, mouse);
            Require(box.IsHeld && box.GetComponent<Rigidbody>().isKinematic, "Left click picks up targeted carton");
            Require(!box.GetComponent<BoxCollider>().enabled, "Held carton collision disabled");
            Require(box.GetComponent<Animator>().GetBool("IsOpen"), "Pickup requests open animation");
            Press(player, keyboard);
            // Walk and turn the view repeatedly, including physics steps between poses.
            Physics.simulationMode = SimulationMode.Script;
            for (int frame = 0; frame < 90; frame++)
            {
                camera.transform.position += new Vector3(.01f, 0f, .005f);
                camera.transform.Rotate(0f, 1f, 0f);
                Press(player, keyboard);
                Physics.SyncTransforms();
                Physics.Simulate(1f / 60f);
                var anchor = (Transform)Field("holdAnchor").GetValue(player);
                Require(Vector3.Distance(box.transform.position, anchor.position) < .001f, "Held carton follows moving camera after physics");
                Require(Vector3.Distance(box.GetComponent<Rigidbody>().position, anchor.position) < .001f, "Held Rigidbody follows camera");
            }
            Click(player, mouse);
            Require(box.IsHeld, "Left click alone cannot drop a held box");
            Press(player, keyboard);
            // Drop uses the player's clear forward position, with gravity restored.
            camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            Press(player, keyboard, Key.F);
            Require(!box.IsHeld && !box.GetComponent<Rigidbody>().isKinematic, "F releases carton");
            Require(box.GetComponent<BoxCollider>().enabled, "Dropped carton collision restored");
            Require(!box.GetComponent<Animator>().GetBool("IsOpen"), "Drop requests closing animation");
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 180; frame++)
            {
                Physics.Simulate(1f / 60f);
            }
            Require(box.GetComponent<BoxCollider>().bounds.min.y > -.03f, "Dropped carton rests above floor");
            Require(box.GetComponent<Rigidbody>().linearVelocity.magnitude < .1f, "Dropped carton settles");
            // Every stocked carton should still be supported after three seconds of physics.
            var stocked = UnityEngine.Object.FindObjectsByType<PickableBox>(FindObjectsSortMode.None).Where(item => item != box).ToArray();
            Require(stocked.Length == 15, "15 stocked delivery boxes remain present");
            Require(stocked.All(item => item.GetComponent<BoxCollider>().bounds.min.y > .1f), "Shelf supports all stocked cartons");
            // Occupied space cannot be used as a drop destination.
            Require(!box.CanDrop(stocked[0].transform.position, stocked[0].transform.rotation, player.transform), "Overlapping drop rejected");
            box.transform.position = new Vector3(-3f, .6f, 5f);
            Physics.SyncTransforms();
            Press(player, keyboard);
            Click(player, mouse);
            Require(!box.IsHeld, "Out-of-reach carton cannot be picked up");
            var dot = GameObject.Find("Crosshair Dot").GetComponent<Image>();
            var rect = dot.rectTransform;
            Require(dot.sprite != null && !dot.raycastTarget, "Round crosshair sprite exists and does not block input");
            Require(rect.anchoredPosition == Vector2.zero && rect.anchorMin == new Vector2(.5f, .5f) && rect.anchorMax == rect.anchorMin, "Crosshair is screen-centred");
            Require(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(item => item.enabled && item.gameObject.activeInHierarchy) == 1, "Only the first-person camera renders");
            File.WriteAllText("Library/BoxInteractionVerification.txt", "PASS: virtual left click picks up and F drops through InputSystem_Actions; left click cannot drop; held Transform and Rigidbody follow 90 moving and turning physics frames; open/close Animator requests; held/dropped collider and Rigidbody states; floor settling after 180 physics steps; all 15 stocked boxes supported; occupied drop rejected; reach limit; circular centred crosshair; only one active camera.\n");
        }
        finally
        {
            Physics.simulationMode = simulationMode;
            Field("interact").SetValue(player, original);
            Field("drop").SetValue(player, originalDrop);
            asset.Disable();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            UnityEngine.Object.DestroyImmediate(asset);
            if (box.IsHeld)
            {
                box.Drop(boxPosition, boxRotation);
            }
            box.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            box.GetComponent<Rigidbody>().angularVelocity = Vector3.zero;
            box.transform.SetPositionAndRotation(boxPosition, boxRotation);
            box.GetComponent<Rigidbody>().Sleep();
            camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            follow.enabled = followEnabled;
        }
    }

    // Send one virtual left click through the interaction binding.
    static void Click(PlayerInteraction player, Mouse mouse)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        InputSystem.Update();
        typeof(PlayerInteraction).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
    }

    // Advance a virtual key state and run the same late update used during gameplay.
    static void Press(PlayerInteraction player, Keyboard keyboard, params Key[] keys)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        InputSystem.Update();
        typeof(PlayerInteraction).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
    }

    // Find a private interaction field so the verifier can temporarily substitute test input.
    static FieldInfo Field(string name)
    {
        return typeof(PlayerInteraction).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    }

    // Stop at the first failed check and report which behavior failed.
    static void Require(bool condition, string check)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Box interaction verification failed: " + check);
        }
    }
}
