using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Show how many cartons and product units are stored on the rack the player is inspecting.
public sealed class StorageStockHud : MonoBehaviour
{
    // Scene bindings for the rack card on the player HUD.
    [SerializeField] GameObject card;
    [SerializeField] Text heading;
    [SerializeField] Text summary;
    [SerializeField] Text products;
    [SerializeField] Text status;

    // Cache the current rack's totals and keep action feedback visible briefly.
    StockroomRack current;
    int revision;
    float visibleUntil;
    string actionText;

    // Keep the current rack visible while aiming or briefly after a storage action.
    public void Show(StockroomRack target, int bay)
    {
        if (target == null && (current == null || Time.unscaledTime >= visibleUntil))
        {
            Hide();
            return;
        }

        StockroomRack rack = target != null ? target : current;
        if (rack != current || revision != rack.Revision)
        {
            if (rack != current)
            {
                actionText = null;
            }
            UpdateSummary(rack);
        }

        if (rack == current && Time.unscaledTime < visibleUntil && !string.IsNullOrEmpty(actionText))
        {
            status.text = actionText;
        }
        else if (target != null)
        {
            PickableBox carton = rack.CartonIn(bay);
            status.text = carton == null ? $"Tier {bay + 1} is empty" : $"Tier {bay + 1} · {CartonName(carton)}";
        }
        card.SetActive(true);
    }

    // Show action feedback and refresh the rack totals after a transfer.
    public void Confirm(StockroomRack rack, int bay, string action)
    {
        Show(rack, bay);
        visibleUntil = Time.unscaledTime + 3f;
        actionText = action;
        status.text = action;
    }

    // Hide the rack card during menus and when player interaction is disabled.
    public void Hide()
    {
        if (card != null)
        {
            card.SetActive(false);
        }
    }

    // Format the name and count of the carton on the selected tier.
    static string CartonName(PickableBox carton)
    {
        return string.IsNullOrEmpty(carton.Contents) ? "Unlabeled carton" : $"{carton.Contents} ×{carton.Units}";
    }

    // Count the stored cartons and group their remaining units by product.
    void UpdateSummary(StockroomRack rack)
    {
        current = rack;
        revision = rack.Revision;
        heading.text = $"Stockroom · {rack.RackName}";
        int cartons = 0;
        int units = 0;
        var byProduct = new Dictionary<string, int>();
        for (int i = 0; i < rack.BayCount; i++)
        {
            PickableBox box = rack.CartonIn(i);
            if (box == null)
            {
                continue;
            }
            cartons++;
            units += box.Units;
            string product = string.IsNullOrEmpty(box.Contents) ? "Unlabeled carton" : box.Contents;
            byProduct.TryGetValue(product, out int count);
            byProduct[product] = count + box.Units;
        }
        summary.text = $"{cartons}/{rack.BayCount} cartons · {units} units";
        var lines = new StringBuilder();
        foreach (var entry in byProduct)
        {
            lines.AppendLine($"{entry.Key}  ×{entry.Value}");
        }
        products.text = lines.ToString().TrimEnd();
    }
}
