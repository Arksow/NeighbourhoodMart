using System;
using UnityEngine;

// Slide out a register tray and route clicks on its money and controls.
public sealed class CashDrawer : MonoBehaviour
{
    static readonly int[] CoinDenominations = { 1, 5, 10, 20, 50, 100 };

    [SerializeField] Transform tray;
    [SerializeField] GameObject closedFront;
    [SerializeField] Vector3 openOffset = new Vector3(0f, 0f, -.50f);
    [SerializeField] CheckoutTarget[] coinSlots;
    [SerializeField] CheckoutTarget[] noteSlots;
    [SerializeField] CheckoutTarget undoButton;
    [SerializeField] CheckoutTarget clearButton;
    [SerializeField] CheckoutTarget giveButton;

    Vector3 closedPosition;
    Action<int> take;
    Action undo;
    Action clear;
    Action give;

    // Bind the labelled cash compartments once, from smallest to largest denomination.
    void Awake()
    {
        closedPosition = tray.localPosition;
        BindSlots(coinSlots, CoinDenominations);
        BindSlots(noteSlots, CheckoutCounter.CashDenominations);
        undoButton.Configure("Left click: put back the last coin or bill", () => undo?.Invoke());
        clearButton.Configure("Left click: put all selected change back", () => clear?.Invoke());
        giveButton.Configure("Left click: give selected change", () => give?.Invoke());
        tray.gameObject.SetActive(false);
        closedFront?.SetActive(true);
    }

    void BindSlots(CheckoutTarget[] slots, int[] denominations)
    {
        for (int index = 0; index < denominations.Length; index++)
        {
            int cents = denominations[index];
            slots[index].Configure($"Left click: take {StockOrderingMenu.Money(cents)}", () => take?.Invoke(cents));
        }
    }

    // Slide on unscaled time so changes to the day clock do not affect the drawer.
    void Update()
    {
        if (!tray.gameObject.activeSelf)
        {
            return;
        }

        Vector3 target = take != null ? closedPosition + openOffset : closedPosition;
        tray.localPosition = Vector3.MoveTowards(tray.localPosition, target, 2.5f * Time.unscaledDeltaTime);
        if (take == null && tray.localPosition == closedPosition)
        {
            tray.gameObject.SetActive(false);
            closedFront?.SetActive(true);
        }
    }

    public void Open(Action<int> takeMoney, Action undoLast, Action clearSelection, Action handBack)
    {
        take = takeMoney;
        undo = undoLast;
        clear = clearSelection;
        give = handBack;
        closedFront?.SetActive(false);
        tray.gameObject.SetActive(true);
    }

    // Stop accepting inputs as soon as the sale finishes or the customer leaves.
    public void Close()
    {
        take = null;
        undo = null;
        clear = null;
        give = null;
    }
}
