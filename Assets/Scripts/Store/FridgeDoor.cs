using UnityEngine;

// Swing the imported door around its hinge while its panel and handle colliders follow.
public sealed class FridgeDoor : MonoBehaviour
{
    [SerializeField] BoxCollider handle;
    [SerializeField] float openAngle = 90f;

    const float SwingSpeed = 250f;
    Quaternion closedRotation;
    Vector3 hingeAxis;
    float angle;
    bool open;

    void Awake()
    {
        closedRotation = transform.localRotation;
        hingeAxis = transform.parent.InverseTransformDirection(Vector3.up);
    }

    public bool IsHandle(Collider target) => target == handle;

    public void Toggle()
    {
        open = !open;
        enabled = true;
    }

    // Reverse smoothly if the player clicks the handle again mid-swing.
    void Update()
    {
        float target = open ? openAngle : 0f;
        angle = Mathf.MoveTowards(angle, target, SwingSpeed * Time.deltaTime);
        transform.localRotation = Quaternion.AngleAxis(angle, hingeAxis) * closedRotation;
        enabled = angle != target;
    }
}
