using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Exercise the real Humanoid controller transitions rather than just checking clip references.
public static class PlayerBoxAnimationVerification
{
    // Exercise the carry animator and report whether the player and carton stay in sync.
    [MenuItem("NeighbourhoodMart/Verify Player Carry Animation")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Enter Play Mode first.");
        }
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerBoxAnimation>();
        var box = GameObject.Find("Box Animation Test").GetComponent<PickableBox>();
        Animator animator = player.GetComponent<Animator>();
        Vector3 position = player.transform.position;
        try
        {
            player.BeginCarry(box);
            Advance(player, animator, .15f);
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName("CarryJog"), "Immediate transition to carry without pickup animation");
            animator.SetFloat("Speed", 1f);
            Advance(player, animator, .3f);
            Require(Array.Exists(animator.GetCurrentAnimatorClipInfo(0), clip => clip.clip.name == "Walk" && clip.weight > .9f), "Carry walk uses walking legs: " + string.Join(", ", animator.GetCurrentAnimatorClipInfo(0).Select(clip => clip.clip.name + "=" + clip.weight)) + "; Speed=" + animator.GetFloat("Speed"));
            Require(animator.GetLayerWeight(animator.GetLayerIndex("Carry Arms")) > 0f, "Carry arm overlay blends in");
            animator.SetFloat("Speed", 2f);
            Advance(player, animator, .3f);
            Require(Array.Exists(animator.GetCurrentAnimatorClipInfo(0), clip => clip.clip.name == "CarryJog" && clip.weight > .9f), "Carry jog uses the downloaded carrying clip");
            player.EndCarry();
            Advance(player, animator, .3f);
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion") && !animator.GetBool("HoldingBox"), "Drop restores normal locomotion");
            Require(Vector3.Distance(player.transform.position, position) < .001f && !animator.applyRootMotion, "Animation does not move the player root");
            File.WriteAllText("Library/PlayerPickupCarryVerification.txt", "PASS: immediate carry without pickup animation; walking and CarryJog clip blending; upper-body carry layer; drop returns to locomotion; root motion remains disabled.\n");
        }
        finally
        {
            player.EndCarry();
            animator.SetFloat("Speed", 0f);
            Advance(player, animator, .3f);
        }
    }

    // Advance Animator playback and the runtime arm-weight blend together.
    static void Advance(PlayerBoxAnimation player, Animator animator, float seconds)
    {
        for (int i = 0; i < Mathf.CeilToInt(seconds * 60f); i++)
        {
            typeof(PlayerBoxAnimation).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
            animator.Update(1f / 60f);
        }
    }

    // Report the player carry behavior that failed.
    static void Require(bool condition, string check)
    {
        if (!condition)
        {
            File.WriteAllText("Library/PlayerPickupCarryVerification.txt", "FAIL: " + check + "\n");
            throw new InvalidOperationException("Player pickup/carry verification failed: " + check);
        }
    }
}
