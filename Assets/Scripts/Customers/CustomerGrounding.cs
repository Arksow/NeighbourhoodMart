using System.Collections.Generic;
using UnityEngine;

// Ground the visible shoes while the navigation agent follows its route independently.
public sealed class CustomerGrounding : MonoBehaviour
{
    [SerializeField] Transform visual;
    [SerializeField] LayerMask ground;

    readonly List<Vector3> vertices = new List<Vector3>();
    SkinnedMeshRenderer[] renderers;
    Mesh pose;

    // Reuse one mesh and vertex buffer for the low-poly character's animated poses.
    void Awake()
    {
        renderers = visual.GetComponentsInChildren<SkinnedMeshRenderer>();
        pose = new Mesh { name = "Customer Ground Pose" };
        pose.MarkDynamic();
    }

    // Run after animation and align the lowest visible shoe to the physical floor.
    void LateUpdate()
    {
        Vector3 probe = transform.position + Vector3.up * .45f;
        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit floor, 1.15f, ground, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        float lowest = float.PositiveInfinity;
        foreach (var skin in renderers)
        {
            // BakeMesh includes the model scale here, so only world rotation and position are needed.
            skin.BakeMesh(pose, true);
            pose.GetVertices(vertices);
            Vector3 worldUpInPose = Quaternion.Inverse(skin.transform.rotation) * Vector3.up;
            float originY = skin.transform.position.y;
            foreach (Vector3 vertex in vertices)
            {
                lowest = Mathf.Min(lowest, originY + Vector3.Dot(worldUpInPose, vertex));
            }
        }

        if (!float.IsPositiveInfinity(lowest))
        {
            visual.position += Vector3.up * (floor.point.y - lowest + .001f);
        }
    }

    // Release the mesh used only for sampling the current pose.
    void OnDestroy()
    {
        Destroy(pose);
    }
}
