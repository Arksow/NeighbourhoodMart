using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// A real Game-view input check complements the isolated virtual-key regression.
public static class LivePickupVerification
{
    static PlayerInteraction player;
    static float deadline;
    static bool pickedUp;
    static bool moved;
    static bool dropped;
    static bool cursorChecked;
    static Vector3 firstPosition;
    static float worstError;

    // Move the player into position and begin observing live pickup input.
    [MenuItem("NeighbourhoodMart/Prepare Live Pickup Walk Test")]
    public static void Prepare()
    {
        if (!EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Enter Play Mode first.");
        }
        player = UnityEngine.Object.FindFirstObjectByType<PlayerInteraction>();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.SetPositionAndRotation(new Vector3(1.5f, .03f, 1.9f), Quaternion.identity);
        controller.enabled = true;
        var follow = Camera.main.GetComponent<CameraFollowTarget>();
        typeof(CameraFollowTarget).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(follow, -5.3f);
        pickedUp = moved = dropped = cursorChecked = false;
        worstError = 0f;
        deadline = Time.realtimeSinceStartup + 900f;
        EditorApplication.update -= Observe;
        EditorApplication.update += Observe;
    }

    // Observe rendered gameplay frames without synthesising or replacing player input.
    static void Observe()
    {
        if (!EditorApplication.isPlaying || player == null || Time.realtimeSinceStartup > deadline)
        {
            EditorApplication.update -= Observe;
            return;
        }
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var box = (PickableBox)typeof(PlayerInteraction).GetField("heldBox", flags).GetValue(player);
        var anchor = (Transform)typeof(PlayerInteraction).GetField("holdAnchor", flags).GetValue(player);
        cursorChecked |= Cursor.lockState == CursorLockMode.Locked && !Cursor.visible;
        if (box != null)
        {
            if (!pickedUp)
            {
                firstPosition = player.transform.position;
            }
            pickedUp = true;
            moved |= Vector3.Distance(firstPosition, player.transform.position) > .25f;
            worstError = Mathf.Max(worstError, Vector3.Distance(box.transform.position, anchor.position));
        }
        else if (pickedUp)
        {
            dropped = true;
        }
        File.WriteAllText("Library/LivePickupVerification.txt", "Real Game-view input: pickedUp=" + pickedUp + "; moved=" + moved + "; dropped=" + dropped + "; hint=" + typeof(PlayerInteraction).GetField("message", flags).GetValue(player) + "; max carry position error=" + worstError.ToString("F6") + " m; cursor locked and hidden=" + cursorChecked + "; current cursor=" + Cursor.lockState + "/visible=" + Cursor.visible + "\n");
        if (pickedUp && moved && dropped && worstError < .001f && cursorChecked)
        {
            File.AppendAllText("Library/LivePickupVerification.txt", "PASS: real left-click pickup, player movement with attached box, F drop, hidden locked gameplay cursor.\n");
            EditorApplication.update -= Observe;
        }
    }
}
