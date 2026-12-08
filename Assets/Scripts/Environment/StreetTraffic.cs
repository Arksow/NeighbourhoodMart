using UnityEngine;

// Move a passing vehicle along its lane and return it to the start off-screen.
public sealed class StreetTraffic : MonoBehaviour
{
    [SerializeField] float startX = -23f;
    [SerializeField] float endX = 23f;
    [SerializeField, Min(0.1f)] float speed = 5.5f;
    [SerializeField] PedestrianCrossing crossing;

    float distance;
    public float HalfLength { get; private set; }

    public bool OccupiesCrossing(float crossingX, float halfWidth)
    {
        float direction = Mathf.Sign(endX - startX);
        float fromCenter = (transform.position.x - crossingX) * direction;
        float edge = halfWidth + HalfLength;
        return fromCenter > -edge + .015f && fromCenter < edge;
    }

    // Start at the vehicle's current distance along its lane.
    void OnEnable()
    {
        distance = Mathf.Abs(transform.localPosition.x - startX);
        HalfLength = 0f;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            Bounds bounds = renderer.bounds;
            HalfLength = Mathf.Max(HalfLength, Mathf.Abs(bounds.center.x - transform.position.x) + bounds.extents.x);
        }
    }

    // Advance the vehicle and wrap it when it reaches the end of its route.
    void Update()
    {
        float laneLength = Mathf.Abs(endX - startX);
        if (laneLength < 0.01f)
            return;

        float direction = Mathf.Sign(endX - startX);
        float travel = speed * Time.deltaTime;
        if (crossing != null)
        {
            travel = crossing.LimitTravel(this, direction, travel);
        }
        distance = Mathf.Repeat(distance + travel, laneLength);
        Vector3 position = transform.localPosition;
        position.x = startX + direction * distance;
        transform.localPosition = position;
    }
}
