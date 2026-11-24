using UnityEngine;

// Move a passing vehicle along its lane and return it to the start off-screen.
public sealed class StreetTraffic : MonoBehaviour
{
    [SerializeField] float startX = -23f;
    [SerializeField] float endX = 23f;
    [SerializeField, Min(0.1f)] float speed = 5.5f;

    float distance;

    // Start at the vehicle's current distance along its lane.
    void OnEnable()
    {
        distance = Mathf.Abs(transform.localPosition.x - startX);
    }

    // Advance the vehicle and wrap it when it reaches the end of its route.
    void Update()
    {
        float laneLength = Mathf.Abs(endX - startX);
        if (laneLength < 0.01f)
            return;

        distance = Mathf.Repeat(distance + speed * Time.deltaTime, laneLength);
        Vector3 position = transform.localPosition;
        position.x = startX + Mathf.Sign(endX - startX) * distance;
        transform.localPosition = position;
    }
}
