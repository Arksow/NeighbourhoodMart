using UnityEngine;
using UnityEngine.AI;

// Slide the two entrance panels apart when someone approaches either side.
public sealed class AutomaticEntranceDoor : MonoBehaviour
{
    [SerializeField] Transform leftPanel;
    [SerializeField] Transform rightPanel;
    [SerializeField, Min(.1f)] float slideDistance = .98f;
    [SerializeField, Min(.1f)] float travelTime = .42f;
    [SerializeField, Min(0f)] float holdOpenTime = 1.2f;
    [SerializeField] Vector3 detectionHalfSize = new Vector3(1.3f, 1f, 1.8f);

    readonly Collider[] nearby = new Collider[32];
    Vector3 leftClosed;
    Vector3 rightClosed;
    float openAmount;
    float closeAfter;

    // Remember the closed positions before the panels begin moving.
    void Awake()
    {
        leftClosed = leftPanel.localPosition;
        rightClosed = rightPanel.localPosition;
    }

    // Keep the doorway open while occupied and time the close after it clears.
    void FixedUpdate()
    {
        if (HasApproachingActor())
        {
            closeAfter = Time.time + holdOpenTime;
        }

        float target = Time.time < closeAfter ? 1f : 0f;
        openAmount = Mathf.MoveTowards(openAmount, target, Time.fixedDeltaTime / travelTime);
        leftPanel.localPosition = leftClosed - Vector3.right * (slideDistance * openAmount);
        rightPanel.localPosition = rightClosed + Vector3.right * (slideDistance * openAmount);
    }

    // Detect players, entering or exiting shoppers, and cartons in the sliding panels' path.
    bool HasApproachingActor()
    {
        Vector3 center = transform.TransformPoint(Vector3.up);
        int count = Physics.OverlapBoxNonAlloc(center, detectionHalfSize, nearby, transform.rotation,
            ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider hit = nearby[i];
            var agent = hit.GetComponentInParent<NavMeshAgent>();
            if (hit is CharacterController || (agent != null &&
                (!agent.TryGetComponent(out CustomerRoute customer) || customer.IsUsingStoreEntrance)))
            {
                return true;
            }
            if (hit.GetComponentInParent<PickableBox>() != null
                && Mathf.Abs(transform.InverseTransformPoint(hit.bounds.center).z) < .35f)
            {
                return true;
            }
        }
        return false;
    }
}
