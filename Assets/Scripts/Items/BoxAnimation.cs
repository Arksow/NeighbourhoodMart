using UnityEngine;

// Controls only the box's flap animation; it does not pick up items or move the box.
[RequireComponent(typeof(Animator))]
public sealed class BoxAnimation : MonoBehaviour
{
    [SerializeField, Tooltip("Toggle during Play Mode to open or close the box.")] bool isOpen;
    Animator animator;
    static readonly int IsOpenParameter = Animator.StringToHash("IsOpen");

    // Cache the Animator on this box instance.
    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    // All boxes begin in their configured state; the default is closed.
    void Start()
    {
        ApplyState();
    }

    // Inspector changes update the Animator while testing in Play Mode.
    void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplyState();
        }
    }

    // Request the open flap pose.
    [ContextMenu("Open Box")]
    public void Open()
    {
        isOpen = true;
        ApplyState();
    }

    // Request the closed flap pose.
    [ContextMenu("Close Box")]
    public void Close()
    {
        isOpen = false;
        ApplyState();
    }

    // A future interaction callback can call this without knowing the Animator parameter name.
    public void Toggle()
    {
        isOpen = !isOpen;
        ApplyState();
    }

    // Keep one place responsible for changing the Animator's target state.
    void ApplyState()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
        animator.SetBool(IsOpenParameter, isOpen);
    }
}
