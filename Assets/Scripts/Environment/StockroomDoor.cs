using UnityEngine;
using UnityEngine.AI;

// Open the stockroom door for the player and keep navigation in sync with its swing.
public sealed class StockroomDoor : MonoBehaviour
{
    [SerializeField] BoxCollider leaf;
    [SerializeField] NavMeshObstacle closedDoorObstacle;
    [SerializeField] float swingAngle = -88f;
    [SerializeField, Min(1f)] float degreesPerSecond = 180f;
    [SerializeField, Min(0f)] float holdOpenTime = 1f;
    [SerializeField] Vector3 approachHalfSize = new Vector3(.95f, 1.1f, 1.85f);

    readonly Collider[] nearby = new Collider[24];
    float angle;
    float closeAfter;
    float openAngle;

    // Open from either side, then wait before closing when the player leaves.
    void FixedUpdate()
    {
        CharacterController player = FindApproachingPlayer();
        if (player != null)
        {
            if (angle == 0f)
            {
                // Choose the swing once per opening so the leaf moves away from the player.
                float side = transform.parent.InverseTransformPoint(player.transform.position).z;
                openAngle = side == 0f ? swingAngle : Mathf.Abs(swingAngle) * Mathf.Sign(side);
            }
            closeAfter = Time.time + holdOpenTime;
        }

        float target = player != null || Time.time < closeAfter ? openAngle : 0f;
        float nextAngle = Mathf.MoveTowards(angle, target, degreesPerSecond * Time.fixedDeltaTime);
        if (nextAngle == angle || IsObstructed(nextAngle))
        {
            return;
        }

        angle = nextAngle;
        transform.localRotation = Quaternion.Euler(0f, angle, 0f);
        closedDoorObstacle.enabled = Mathf.Abs(angle) < Mathf.Abs(swingAngle) - 1f;
    }

    // Check the stationary doorway frame so the detection zone does not rotate with the leaf.
    CharacterController FindApproachingPlayer()
    {
        Transform frame = transform.parent;
        int count = Physics.OverlapBoxNonAlloc(frame.TransformPoint(Vector3.up), approachHalfSize, nearby,
            frame.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (nearby[i] is CharacterController player && player.GetComponent<PlayerController>() != null)
            {
                return player;
            }
        }
        return null;
    }

    // Check the next position of the door against people and cartons.
    bool IsObstructed(float nextAngle)
    {
        Quaternion nextRotation = transform.parent.rotation * Quaternion.Euler(0f, nextAngle, 0f);
        Vector3 leafOffset = transform.InverseTransformPoint(leaf.transform.TransformPoint(leaf.center));
        Vector3 center = transform.position + nextRotation * leafOffset;
        Vector3 halfSize = Vector3.Scale(leaf.size, leaf.transform.lossyScale) * .5f;
        halfSize.z += .04f;
        int count = Physics.OverlapBoxNonAlloc(center, halfSize, nearby, nextRotation, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider hit = nearby[i];
            if (hit is CharacterController || hit.GetComponentInParent<NavMeshAgent>() != null
                || hit.GetComponentInParent<PickableBox>() != null)
            {
                return true;
            }
        }
        return false;
    }
}
