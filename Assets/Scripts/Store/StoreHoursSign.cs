using UnityEngine;
using UnityEngine.UI;

// Show the same trading state on both faces of the sign by the front doors.
[RequireComponent(typeof(BoxCollider))]
public sealed class StoreHoursSign : MonoBehaviour
{
    [SerializeField] StoreDayFlow storeDay;
    [SerializeField] Texture2D artwork;
    [SerializeField] Rect openRegion;
    [SerializeField] Rect closedRegion;
    readonly RawImage[] faces = new RawImage[2];
    Camera viewCamera;

    // Give each side a correctly oriented face; both share the same world collider.
    void Awake()
    {
        for (int i = 0; i < faces.Length; i++)
        {
            bool front = i == 0;
            var face = new GameObject(front ? "Street Face" : "Store Face", typeof(RectTransform), typeof(Canvas));
            var rect = face.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.localPosition = Vector3.forward * (front ? -.092f : .092f);
            rect.localRotation = Quaternion.Euler(0, front ? 0 : 180, 0);
            rect.localScale = Vector3.one * .0015f;
            rect.sizeDelta = new Vector2(440, 241);
            face.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var content = new GameObject("Sign Artwork", typeof(RectTransform), typeof(RawImage));
            var imageRect = content.GetComponent<RectTransform>();
            imageRect.SetParent(rect, false);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            faces[i] = content.GetComponent<RawImage>();
            faces[i].texture = artwork;
            faces[i].raycastTarget = false;
        }
        ShowOpen(false);
    }

    // Select the near face so the double-sided UI never shows mirrored lettering.
    void LateUpdate()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (viewCamera != null)
        {
            bool outside = transform.InverseTransformPoint(viewCamera.transform.position).z < 0f;
            faces[0].enabled = outside;
            faces[1].enabled = !outside;
        }
    }

    // Apply the correct portion of the source art to both faces.
    public void ShowOpen(bool open)
    {
        for (int i = 0; i < faces.Length; i++)
        {
            faces[i].uvRect = open ? openRegion : closedRegion;
        }
    }

    public string Prompt => storeDay.IsOpen ? "Left click: close the store" : "Left click: open the store";
    public void Click() => storeDay.ToggleStore();
}
