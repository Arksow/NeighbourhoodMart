using UnityEngine;
using UnityEngine.Rendering;

// Render the whole board only for cameras on its street-facing side.
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class FrontOnlySign : MonoBehaviour
{
    Renderer[] signParts;

    void OnEnable()
    {
        signParts = GetComponentsInChildren<Renderer>();
        RenderPipelineManager.beginCameraRendering += ApplyVisibility;
        RenderPipelineManager.endCameraRendering += RestoreVisibility;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyVisibility;
        RenderPipelineManager.endCameraRendering -= RestoreVisibility;
        SetHidden(false);
    }

    // The signs' fronts point along local negative Z. Orthographic views use camera direction.
    void ApplyVisibility(ScriptableRenderContext context, Camera camera)
    {
        Vector3 towardCamera = camera.orthographic
            ? -camera.transform.forward
            : camera.transform.position - transform.position;
        SetHidden(Vector3.Dot(-transform.forward, towardCamera) <= 0f);
    }

    void RestoreVisibility(ScriptableRenderContext context, Camera camera)
    {
        SetHidden(false);
    }

    // Reset after each camera so another view can make its own visibility decision.
    void SetHidden(bool hidden)
    {
        foreach (var part in signParts)
        {
            if (part != null)
            {
                part.forceRenderingOff = hidden;
            }
        }
    }
}
