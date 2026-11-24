using UnityEngine;

// Controls the carry pose and hand placement after an immediate pickup.
[RequireComponent(typeof(Animator))]
public sealed class PlayerBoxAnimation : MonoBehaviour
{
    Animator animator;
    PickableBox carriedBox;
    static readonly int Holding = Animator.StringToHash("HoldingBox");

    // Cache the animator that controls the player pose.
    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    // Enter carrying immediately without a reaching animation or movement pause.
    public void BeginCarry(PickableBox box)
    {
        carriedBox = box;
        animator.SetBool(Holding, true);
        animator.CrossFadeInFixedTime("CarryJog", .08f, 0);
    }

    // Dropping cancels the carry overlay and restores normal locomotion immediately.
    public void EndCarry()
    {
        carriedBox = null;
        animator.SetBool(Holding, false);
        animator.CrossFadeInFixedTime("Locomotion", .12f, 0);
    }

    // The upper-body layer holds the arms while the base layer animates walking/jogging.
    void Update()
    {
        int layer = animator.GetLayerIndex("Carry Arms");
        if (layer >= 0)
        {
            float weight = carriedBox != null ? 1f : 0f;
            animator.SetLayerWeight(layer, Mathf.MoveTowards(animator.GetLayerWeight(layer), weight, Time.deltaTime * 8f));
        }
    }

    // Humanoid hand IK fits both hands to the actual resized box instead of an assumed width.
    void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != animator.GetLayerIndex("Carry Arms") || carriedBox == null)
        {
            return;
        }
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }
        BoxCollider collider = carriedBox.GetComponent<BoxCollider>();
        float halfWidth = collider.size.x * carriedBox.transform.lossyScale.x * .5f;
        Vector3 center = carriedBox.transform.TransformPoint(collider.center);
        SetHand(AvatarIKGoal.LeftHand, center - camera.transform.right * halfWidth - camera.transform.up * .04f);
        SetHand(AvatarIKGoal.RightHand, center + camera.transform.right * halfWidth - camera.transform.up * .04f);
    }

    // Leave wrist rotation to the imported carry animation, adjusting only the contact position.
    void SetHand(AvatarIKGoal hand, Vector3 position)
    {
        animator.SetIKPositionWeight(hand, 1f);
        animator.SetIKPosition(hand, position);
    }
}
