using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Manual Play Mode regression checks using virtual input devices.
public static class PlayerCameraVerification
{
    // Simulate mouse input and verify eye height, turning, and camera stability.
    [MenuItem("Aislehaven/Verify Player Camera")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Enter Play Mode to verify the camera.");
        }
        var camera = UnityEngine.Object.FindFirstObjectByType<CameraFollowTarget>();
        var target = (Transform)Field("target").GetValue(camera);
        Quaternion originalRotation = target.rotation;
        var asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
        var mouse = InputSystem.AddDevice<Mouse>();
        string[] fields =
        {
            "look", "pitch"
        };
        object[] original = new object[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            original[i] = Field(fields[i]).GetValue(camera);
        }
        try
        {
            // Isolate test input from the user's physical mouse and keyboard.
            asset.devices = new InputDevice[]
            {
                mouse
            };
            var map = asset.FindActionMap("Player", true);
            map.Enable();
            Field("look").SetValue(camera, map.FindAction("Look", true));
            Field("pitch").SetValue(camera, 0f);

            // Mouse motion must turn the body without holding a button.
            InputSystem.QueueStateEvent(mouse, new MouseState
            {
                delta = new Vector2(100, 40)
            });
            InputSystem.Update();
            Tick(camera);
            Require(Quaternion.Angle(target.rotation, originalRotation) > 1f, "mouse turns player");
            Require(Mathf.Abs(Mathf.DeltaAngle(camera.transform.eulerAngles.y, target.eulerAngles.y)) < .01f, "camera follows player heading");
            VerifyEyePosition(camera);
            Require(camera.transform.forward.y > 0, "mouse tilts view upward");

            // Look down and verify the camera excludes the body without disabling the model.
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(0f, -800f) });
            InputSystem.Update();
            Tick(camera);
            Require(camera.transform.forward.y < -.95f, "camera can look down");
            VerifyEyePosition(camera);
            int bodyMask = LayerMask.GetMask("PlayerBody");
            int cameraMask = camera.GetComponent<Camera>().cullingMask;
            var body = target.GetComponentsInChildren<Renderer>();
            Require(body.Length > 0 && bodyMask != 0, "body renderers and their layer exist");
            foreach (var renderer in body)
            {
                int rendererMask = 1 << renderer.gameObject.layer;
                Require((rendererMask & bodyMask) != 0 && (rendererMask & cameraMask) == 0,
                    "the first-person camera hides the body");
                Require(renderer.enabled && !renderer.forceRenderingOff, "body can render in other cameras");
            }
            Require(target.GetComponent<Animator>().cullingMode == AnimatorCullingMode.AlwaysAnimate,
                "the head and carry pose continue animating while the body is hidden");

            // Scrolling leaves the camera in first person.
            Require(map.FindAction("Zoom") == null, "zoom action removed");
            foreach (float amount in new[]
            {
                120f, -120f
            })
            {
                InputSystem.QueueStateEvent(mouse, new MouseState
                {
                    scroll = new Vector2(0, amount)
                });
                InputSystem.Update();
                Tick(camera);
                VerifyEyePosition(camera);
            }

            // The input asset no longer exposes the removed cursor controls.
            Require(map.FindAction("ReleaseCursor") == null, "Escape cursor action removed");
            Require(map.FindAction("CaptureCursor") == null, "click cursor action removed");
            File.WriteAllText("Library/PlayerCameraVerification.txt", "PASS: simulated InputSystem_Actions input: mouse turns player without buttons; camera follows player heading at eye position; vertical look; body hidden from the first-person camera; player animation remains enabled; scrolling keeps first person; Escape/click cursor actions removed.\n");
        }
        finally
        {
            // Restore gameplay state and remove virtual devices after the check.
            target.rotation = originalRotation;
            for (int i = 0; i < fields.Length; i++)
            {
                Field(fields[i]).SetValue(camera, original[i]);
            }
            asset.Disable();
            InputSystem.RemoveDevice(mouse);
            UnityEngine.Object.DestroyImmediate(asset);
            typeof(CameraFollowTarget).GetMethod("FollowHead", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(camera, null);
        }
    }

    // Compare against the actual Humanoid head, including its configured eye offset.
    static void VerifyEyePosition(CameraFollowTarget camera)
    {
        var head = (Transform)Field("head").GetValue(camera);
        float offset = (float)Field("eyeHeightOffset").GetValue(camera);
        Require(Vector3.Distance(camera.transform.position, head.position + Vector3.up * offset) < .001f, "first-person eye position");
    }

    // Reflection keeps verification helpers out of the gameplay component's public API.
    static FieldInfo Field(string name)
    {
        return typeof(CameraFollowTarget).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    }

    // Run the camera update so simulated input is applied during the check.
    static void Tick(CameraFollowTarget camera)
    {
        typeof(CameraFollowTarget).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(camera, null);
        typeof(CameraFollowTarget).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(camera, null);
    }

    // Report the specific camera behavior that failed.
    static void Require(bool condition, string check)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Camera verification failed: " + check);
        }
    }
}
