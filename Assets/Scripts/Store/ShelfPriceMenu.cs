using System;
using UnityEngine;
using UnityEngine.UI;

// Open a price editor for the product on the selected shelf tag.
public sealed class ShelfPriceMenu : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Text product;
    [SerializeField] InputField amount;
    [SerializeField] Text cartonTotal;
    [SerializeField] Text feedback;
    [SerializeField] Button save;
    [SerializeField] Button cancel;

    RetailPrice price;
    Action requestClose;
    public bool IsOpen => price != null;

    // Bind the scene controls to the current editing session.
    void Awake()
    {
        save.onClick.AddListener(Save);
        cancel.onClick.AddListener(() => requestClose?.Invoke());
    }

    // Display the current amount and focus the input field for replacement.
    public void Open(RetailPrice selectedPrice, Action onClose)
    {
        price = selectedPrice;
        requestClose = onClose;
        product.text = price.ProductName;
        amount.text = price.EditableAmount;
        cartonTotal.text = $"{price.UnitsPerCarton} units per carton · Current total {price.CartonPrice}";
        feedback.text = "Applies to every shelf carrying this product.";
        panel.SetActive(true);
        amount.Select();
        amount.ActivateInputField();
    }

    // Release the field and close the panel without modifying the price.
    public void Close()
    {
        if (panel != null)
        {
            amount.DeactivateInputField();
            panel.SetActive(false);
        }
        price = null;
        requestClose = null;
    }

    // Validate and apply the unit price, then close when the save succeeds.
    void Save()
    {
        if (price == null)
        {
            return;
        }
        if (!price.TrySet(amount.text))
        {
            feedback.text = "Enter $0.00 to $9999.99 using up to two decimal places.";
            return;
        }
        requestClose?.Invoke();
    }
}
