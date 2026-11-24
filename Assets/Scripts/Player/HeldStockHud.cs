using UnityEngine;
using UnityEngine.UI;

// Show the product icon and remaining quantity for the carried carton.
public sealed class HeldStockHud : MonoBehaviour
{
    [SerializeField] GameObject card;
    [SerializeField] Image productIcon;
    [SerializeField] Text productName;
    [SerializeField] Text quantity;

    // Refresh the carry card from the carton, or hide it when hands are empty.
    public void Show(PickableBox carton)
    {
        if (card == null)
        {
            return;
        }
        if (carton == null || carton.ProductImage == null)
        {
            card.SetActive(false);
            return;
        }

        productIcon.sprite = carton.ProductImage;
        productName.text = carton.Contents;
        quantity.text = $"{carton.Units} units left";
        card.SetActive(true);
    }
}
