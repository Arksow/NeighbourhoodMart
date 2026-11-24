using UnityEngine;
using UnityEngine.UI;

// Show checkout status without interrupting first-person interaction.
public sealed class CheckoutHud : MonoBehaviour
{
    [SerializeField] GameObject statusCard;
    [SerializeField] Text heading;
    [SerializeField] Text detail;
    float hideAt;
    bool hasStatus;
    bool cashierActive;

    // Hide completed receipts once the player has had time to read them.
    void Update()
    {
        if (hideAt > 0f && Time.unscaledTime >= hideAt)
        {
            ResetCheckout();
        }
    }

    public void Show(string title, string message)
    {
        heading.text = title;
        detail.text = message;
        hideAt = 0f;
        hasStatus = true;
        RefreshVisibility();
    }

    public void ShowReceipt(string title, string message)
    {
        Show(title, message);
        hideAt = Time.unscaledTime + 4f;
    }

    public void ResetCheckout()
    {
        hideAt = 0f;
        hasStatus = false;
        RefreshVisibility();
    }

    // Keep the active sale's text ready while the player is away from the register.
    public void SetCashierActive(bool active)
    {
        cashierActive = active;
        RefreshVisibility();
    }

    void RefreshVisibility()
    {
        if (statusCard != null)
        {
            statusCard.SetActive(cashierActive && hasStatus);
        }
    }
}
