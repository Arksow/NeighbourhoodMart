using UnityEngine;

// Keep the hardware pointer hidden during first-person gameplay.
public sealed class GameplayCursor : MonoBehaviour
{
    bool menuOpen;

    // Switch cursor behavior when the menu opens or closes.
    public void SetMenuOpen(bool open)
    {
        menuOpen = open;
        OnApplicationFocus(Application.isFocused);
    }

    // Restore the expected cursor state while the game has focus.
    void Update()
    {
        if (Application.isFocused)
        {
            OnApplicationFocus(true);
        }
    }

    // Choose cursor capture and visibility from the game focus and menu state.
    void OnApplicationFocus(bool focused)
    {
        bool capture = focused && !menuOpen;
        CursorLockMode mode = capture ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != mode)
        {
            Cursor.lockState = mode;
        }
        Cursor.visible = !capture;
    }

    // Return normal cursor control when the component stops.
    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
