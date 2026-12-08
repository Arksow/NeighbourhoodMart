using System;
using System.Globalization;
using UnityEngine;

// Keep one selling price per product, shared by every shelf tag for that product.
public sealed class RetailPrice
{
    public string ProductName { get; }
    public int UnitsPerCarton { get; }
    public int UnitCents { get; private set; }
    public int UnitCostCents { get; }
    public Sprite ProductImage { get; }
    public string UnitPrice => Format(UnitCents);
    public string CartonPrice => Format(UnitCents * UnitsPerCarton);
    public string EditableAmount => (UnitCents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    public event Action Changed;

    // Store prices as integer cents so edits and carton totals stay exact.
    public RetailPrice(string productName, int unitsPerCarton, int unitCents, int unitCostCents = 0, Sprite productImage = null)
    {
        ProductName = productName;
        UnitsPerCarton = unitsPerCarton;
        UnitCents = unitCents;
        UnitCostCents = unitCostCents;
        ProductImage = productImage;
    }

    // Apply a valid price once and let every shelf tag refresh.
    public bool TrySet(string input)
    {
        if (!TryParseAmount(input, out int unitCents))
        {
            return false;
        }

        UnitCents = unitCents;
        Changed?.Invoke();
        return true;
    }

    // Share validation with the live preview so both use the same cents.
    internal static bool TryParseAmount(string input, out int cents)
    {
        cents = 0;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string amount = input.Trim();
        int decimalPoint = amount.IndexOf('.');
        if ((decimalPoint >= 0 && amount.Length - decimalPoint - 1 > 2)
            || !decimal.TryParse(amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal dollars)
            || dollars < 0m || dollars > 9999.99m)
        {
            return false;
        }

        cents = (int)(dollars * 100m);
        return true;
    }

    // Use the same currency format on physical labels and in the editor.
    static string Format(int cents)
    {
        return "$" + (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
