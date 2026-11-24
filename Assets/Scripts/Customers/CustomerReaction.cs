using UnityEngine;

// Float a brief reaction over a shopper and face it toward the gameplay camera.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class CustomerReaction : MonoBehaviour
{
    Transform visual;
    Transform cameraView;
    float height;
    float expires;

    // Attach the reaction to the grounded model and keep it visible for a short time.
    public static void Show(Transform shopper, Transform visual, float height, Sprite icon)
    {
        if (icon == null)
        {
            return;
        }

        var marker = new GameObject("Product Unavailable Reaction", typeof(SpriteRenderer));
        marker.transform.SetParent(shopper, false);
        marker.GetComponent<SpriteRenderer>().sprite = icon;
        var reaction = marker.AddComponent<CustomerReaction>();
        reaction.visual = visual;
        reaction.height = height;
        reaction.expires = Time.time + 2.2f;
        reaction.cameraView = Camera.main != null ? Camera.main.transform : null;
        reaction.UpdatePose();
    }

    // Follow after the model has been adjusted to the ground.
    void LateUpdate()
    {
        if (Time.time >= expires)
        {
            Destroy(gameObject);
            return;
        }
        UpdatePose();
    }

    // Match the camera orientation so the icon remains readable from either side.
    void UpdatePose()
    {
        transform.position = visual.position + Vector3.up * height;
        if (cameraView != null)
        {
            transform.rotation = cameraView.rotation;
        }
    }
}
