using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Verify the shared player input bindings with a virtual keyboard and mouse.
public static class PlayerInputVerification
{
    // Drive movement, sprint, pickup and drop actions without using physical input.
    [MenuItem("Aislehaven/Verify Player Input Bindings")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Enter Play Mode before verifying input.");
        }
        var asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
        Keyboard keyboard = null;
        Mouse mouse = null;
        try
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            asset.devices = new InputDevice[]
            {
                keyboard, mouse
            };
            var map = asset.FindActionMap("Player", true);
            var move = map.FindAction("Move", true);
            var sprint = map.FindAction("Sprint", true);
            var interact = map.FindAction("Interact", true);
            map.Enable();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            Require(Vector2.Distance(move.ReadValue<Vector2>(), Vector2.up) < .001f, "W movement");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            InputSystem.Update();
            Require(sprint.IsPressed(), "Shift sprint");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            InputSystem.Update();
            Require(Vector2.Distance(move.ReadValue<Vector2>(), Vector2.right) < .001f, "Arrow movement");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            Require(move.ReadValue<Vector2>() == Vector2.zero && !sprint.IsPressed(), "Input release");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            InputSystem.Update();
            Require(!interact.WasPerformedThisFrame(), "E does not interact");
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            InputSystem.Update();
            Require(interact.WasPerformedThisFrame(), "left-click interaction");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            InputSystem.Update();
            Require(map.FindAction("Drop", true).WasPerformedThisFrame(), "F drop interaction");
            File.WriteAllText("Library/PlayerInputVerification.txt", "PASS: InputSystem_Actions clone with a virtual keyboard and mouse: W moves forward, Shift activates Sprint, right arrow moves right, release clears movement/sprint. Left click performs Interact immediately; F performs Drop.\n");
        }
        finally
        {
            asset.Disable();
            if (keyboard != null)
            {
                InputSystem.RemoveDevice(keyboard);
            }
            if (mouse != null)
            {
                InputSystem.RemoveDevice(mouse);
            }
            UnityEngine.Object.DestroyImmediate(asset);
        }
    }

    // Report the input binding that failed its check.
    static void Require(bool condition, string check)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Player input check failed: " + check);
        }
    }
}
