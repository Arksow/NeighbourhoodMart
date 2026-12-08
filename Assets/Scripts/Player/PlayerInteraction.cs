using UnityEngine;
using UnityEngine.InputSystem;

// Runs after camera follow so the interaction ray matches the centre dot.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(PlayerInput))]
public sealed class PlayerInteraction : MonoBehaviour
{
    // Aim targets and carry state are updated after the first-person camera.
    [SerializeField, Min(.1f)] float reach = 2.5f;
    Camera viewCamera;
    InputAction interact;
    InputAction drop;
    InputAction cashierAction;
    Transform holdAnchor;
    PickableBox heldBox;
    PickableBox aimedBox;
    SalesShelf aimedShelf;
    StoreHoursSign aimedHoursSign;
    FridgeDoor aimedFridgeDoor;
    bool dayReportOpen;
    ShelfPriceTag aimedPriceTag;
    CheckoutTarget aimedCheckout;
    CheckoutCounter checkoutCounter;
    CheckoutHud checkoutHud;
    StockroomRack aimedRack;
    Vector3 aimedPoint;
    int aimedBay;
    StockOrderingTerminal aimedTerminal;
    StockOrderingTerminal activeTerminal;
    // Input, animation and HUD components used by the interaction actions.
    GameplayCursor gameplayCursor;
    PlayerController playerController;
    HeldStockHud heldStockHud;
    StorageStockHud storageStockHud;
    ShelfPriceMenu shelfPriceMenu;
    CameraFollowTarget cameraFollow;
    string message;
    string feedback;
    float feedbackUntil;
    PlayerBoxAnimation characterAnimation;

    const float CashierEntryRange = 1.15f;

    // A shelf click places one unit immediately, then repeats at a steady rate.
    const float StockHoldDelay = .35f;
    const float StockRepeatInterval = .15f;
    bool stockingHeld;
    float nextStockTime;

    // Use this player's existing action asset rather than polling keyboard keys.
    void Start()
    {
        characterAnimation = GetComponent<PlayerBoxAnimation>();
        viewCamera = Camera.main;
        var actions = GetComponent<PlayerInput>().actions;
        interact = actions.FindAction("Player/Interact", true);
        drop = actions.FindAction("Player/Drop", true);
        cashierAction = actions.FindAction("Player/Cashier", true);
        if (viewCamera == null)
        {
            enabled = false;
            return;
        }
        gameplayCursor = GetComponent<GameplayCursor>();
        playerController = GetComponent<PlayerController>();
        heldStockHud = FindAnyObjectByType<HeldStockHud>();
        storageStockHud = FindAnyObjectByType<StorageStockHud>();
        shelfPriceMenu = FindAnyObjectByType<ShelfPriceMenu>();
        checkoutCounter = FindAnyObjectByType<CheckoutCounter>();
        checkoutHud = FindAnyObjectByType<CheckoutHud>();
        cameraFollow = viewCamera.GetComponent<CameraFollowTarget>();
        holdAnchor = new GameObject("Box Hold Anchor").transform;
        holdAnchor.SetParent(viewCamera.transform, false);
        holdAnchor.localPosition = new Vector3(0f, -.45f, .65f);
    }

    // Follow the camera and route input to world targets, including the checkout and drawer.
    void LateUpdate()
    {
        if (dayReportOpen)
        {
            return;
        }
        if (heldBox != null)
        {
            heldBox.FollowAnchor();
        }
        if (MenuOpen)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                CloseMenu();
            }
            return;
        }

        RefreshTarget();
        if (HandleCashierMode())
        {
            return;
        }

        storageStockHud?.Show(aimedRack, aimedBay);
        if (Mouse.current?.leftButton.wasPressedThisFrame == true)
        {
            stockingHeld = false;
            if (TryClickTarget())
            {
                return;
            }
        }
        // Keep gamepad pickup on its existing action. Mouse input goes through the click handler.
        if (interact.WasPerformedThisFrame() && interact.activeControl?.device is Gamepad)
        {
            TryPickUp();
        }
        TryDropInput();
        RepeatStockWhileHeld();
    }

    // Keep cashier input separate from stock, shelves and other shop interactions.
    bool HandleCashierMode()
    {
        if (InCashierMode)
        {
            if (cashierAction.WasPerformedThisFrame() || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                LeaveCashierMode();
            }
            else if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                aimedCheckout?.Click();
            }
            return true;
        }
        if (!cashierAction.WasPerformedThisFrame() || !CanReachCashier())
        {
            return false;
        }
        if (heldBox != null)
        {
            SetFeedback("Put down what you are carrying before entering cashier mode");
            return true;
        }
        if (!playerController.TryEnterCashier(checkoutCounter.CashierStand))
        {
            SetFeedback("The cashier spot is blocked");
            return true;
        }

        stockingHeld = false;
        storageStockHud?.Hide();
        cameraFollow?.SetPositionLocked(true);
        cameraFollow?.SetPitch(22f);
        checkoutHud?.SetCashierActive(true);
        SetFeedback("");
        return true;
    }

    // Restore normal head tracking and hide register status when leaving the stand.
    void LeaveCashierMode()
    {
        playerController.ExitCashier();
        cameraFollow?.SetPositionLocked(false);
        checkoutHud?.SetCashierActive(false);
        SetFeedback("");
    }

    bool InCashierMode => playerController != null && playerController.InCashierMode;

    // Enter only from near the cashier stand with a clear path to its floor marker.
    bool CanReachCashier()
    {
        if (playerController == null || checkoutCounter == null || checkoutCounter.CashierStand == null)
        {
            return false;
        }

        Vector3 offset = checkoutCounter.CashierStand.position - transform.position;
        float distance = offset.magnitude;
        if (distance > CashierEntryRange || Mathf.Abs(offset.y) > .55f)
        {
            return false;
        }
        return distance < .01f || !TryGetWorldHit(new Ray(transform.position + Vector3.up * .7f, offset / distance), distance, out _);
    }

    // Handle left-click targets before the same input can pick up a carton.
    bool TryClickTarget()
    {
        if (aimedFridgeDoor != null)
        {
            aimedFridgeDoor.Toggle();
            return true;
        }
        if (aimedHoursSign != null)
        {
            aimedHoursSign.Click();
            return true;
        }
        if (aimedCheckout != null)
        {
            return true;
        }
        if (aimedTerminal != null)
        {
            activeTerminal = aimedTerminal;
            activeTerminal.Open(CloseMenu);
            SetMenuControls(true);
            return true;
        }
        if (aimedPriceTag != null && shelfPriceMenu != null)
        {
            SetMenuControls(true);
            shelfPriceMenu.Open(aimedPriceTag.Price, CloseMenu);
            return true;
        }
        if (heldBox == null)
        {
            return TryPickUp();
        }
        if (aimedRack != null && !heldBox.IsLooseStock)
        {
            StoreHeldCarton();
            return true;
        }
        if (aimedShelf != null && heldBox.Units > 0)
        {
            stockingHeld = true;
            nextStockTime = Time.unscaledTime + StockHoldDelay;
            StockHeldCarton();
            return true;
        }
        return false;
    }

    // Repeat only shelf stocking. Moving off the shelf pauses placement until aim returns.
    void RepeatStockWhileHeld()
    {
        if (!stockingHeld)
        {
            return;
        }
        if (Mouse.current?.leftButton.isPressed != true)
        {
            stockingHeld = false;
            return;
        }
        if (heldBox == null || aimedShelf == null || aimedPriceTag != null || Time.unscaledTime < nextStockTime)
        {
            return;
        }

        nextStockTime = Time.unscaledTime + StockRepeatInterval;
        StockHeldCarton();
    }

    // Keep dropping independent from the pickup button.
    void TryDropInput()
    {
        if (heldBox != null && drop.WasPerformedThisFrame())
        {
            TryDrop();
        }
    }

    // Resolve only the first solid hit so walls and other fixtures block interactions.
    void RefreshTarget()
    {
        aimedBox = null;
        aimedShelf = null;
        aimedHoursSign = null;
        aimedFridgeDoor = null;
        aimedCheckout = null;
        aimedPriceTag = null;
        aimedRack = null;
        aimedTerminal = null;
        Ray aimRay = viewCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        if (TryGetWorldHit(aimRay, reach, out RaycastHit hit))
        {
            // The glass blocks access to the shelves. Only the handle toggles the door.
            FridgeDoor fridgeDoor = hit.collider.GetComponent<FridgeDoor>();
            if (fridgeDoor != null && fridgeDoor.IsHandle(hit.collider))
            {
                aimedFridgeDoor = fridgeDoor;
            }
            aimedHoursSign = hit.collider.GetComponent<StoreHoursSign>();
            aimedTerminal = hit.collider.GetComponentInParent<StockOrderingTerminal>();
            aimedBox = hit.collider.GetComponentInParent<PickableBox>();
            aimedShelf = fridgeDoor == null ? hit.collider.GetComponentInParent<SalesShelf>() : null;
            aimedCheckout = hit.collider.GetComponent<CheckoutTarget>();
            aimedPriceTag = hit.collider.GetComponent<ShelfPriceTag>();
            aimedRack = hit.collider.GetComponentInParent<StockroomRack>();
            aimedPoint = hit.point;
            if (aimedRack != null)
            {
                aimedBay = aimedRack.AimedBay(aimedBox != null ? aimedBox.transform.position.y : hit.point.y);
                if (aimedBox == null)
                {
                    aimedBox = aimedRack.CartonIn(aimedBay);
                }
            }
        }

        if (InCashierMode)
        {
            const string exitHint = "E / Esc: leave cashier mode";
            message = aimedCheckout != null ? $"{aimedCheckout.Prompt}   ·   {exitHint}" : exitHint;
        }
        else if (aimedHoursSign != null)
        {
            message = aimedHoursSign.Prompt;
        }
        else if (CanReachCashier())
        {
            message = heldBox == null ? "E: enter cashier mode" : "Put down what you are carrying to enter cashier mode";
        }
        else if (aimedCheckout != null)
        {
            message = "Stand behind the register to enter cashier mode";
        }
        else if (aimedTerminal != null)
        {
            message = "Left click: order stock";
        }
        else if (aimedRack != null && (heldBox == null || !heldBox.IsLooseStock))
        {
            message = heldBox != null
                ? (aimedBox == null ? "Left click: store carton" : "Aim at an empty rack tier")
                : (aimedBox == null ? "Empty storage tier" : "Left click: take stored carton");
        }
        else if (aimedPriceTag != null && shelfPriceMenu != null)
        {
            message = $"Left click: edit {aimedPriceTag.Price.ProductName} price";
        }
        else if (heldBox != null)
        {
            if (heldBox.IsLooseStock)
            {
                message = aimedShelf != null ? "Left click: restock item  ·  F: drop item" : "F: drop item";
            }
            else
            {
                message = aimedShelf != null && heldBox.Units > 0
                    ? "Hold left click: stock shelf  ·  F: drop carton"
                    : "F: drop carton";
            }
        }
        else
        {
            message = aimedBox == null ? "" : string.IsNullOrEmpty(aimedBox.Contents)
                ? "Left click: pick up box"
                : $"Left click: pick up {aimedBox.Contents} ×{aimedBox.Units}";
        }
    }

    // Let the day report take over the cursor, including when a shop panel or checkout was active.
    public void SetDayReportOpen(bool open)
    {
        if (open)
        {
            if (InCashierMode) LeaveCashierMode();
            if (MenuOpen) CloseMenu();
        }
        dayReportOpen = open;
        SetMenuControls(open);
    }

    // Suspend world input while either shop panel has focus.
    bool MenuOpen => activeTerminal != null || (shelfPriceMenu != null && shelfPriceMenu.IsOpen);

    // Close the open shop panel and restore movement, camera look and cursor capture.
    void CloseMenu()
    {
        if (activeTerminal != null)
        {
            activeTerminal.Close();
            activeTerminal = null;
        }
        if (shelfPriceMenu != null && shelfPriceMenu.IsOpen)
        {
            shelfPriceMenu.Close();
        }
        SetMenuControls(false);
    }

    // Keep world input and the storage display out of the way of shop panels.
    void SetMenuControls(bool open)
    {
        if (open)
        {
            stockingHeld = false;
            storageStockHud?.Hide();
        }
        playerController?.SetMovementBlocked(open);
        if (cameraFollow != null)
        {
            cameraFollow.enabled = !open;
        }
        gameplayCursor?.SetMenuOpen(open);
    }

    // Restore the carry display when this component is re-enabled.
    void OnEnable()
    {
        if (heldStockHud != null)
        {
            heldStockHud.Show(heldBox);
        }
    }

    // Hide both inventory displays and release menu controls while inactive.
    void OnDisable()
    {
        if (InCashierMode)
        {
            LeaveCashierMode();
        }
        stockingHeld = false;
        if (heldStockHud != null)
        {
            heldStockHud.Show(null);
        }
        storageStockHud?.Hide();
        if (MenuOpen)
        {
            CloseMenu();
        }
    }

    // Pick up a loose or stored carton when hands are free.
    bool TryPickUp()
    {
        if (heldBox != null || aimedBox == null || aimedBox.IsHeld)
        {
            return false;
        }

        heldBox = aimedBox;
        heldBox.PickUp(holdAnchor);
        SetFeedback("");
        heldStockHud?.Show(heldBox);
        characterAnimation?.BeginCarry(heldBox);
        if (aimedRack != null)
        {
            aimedRack.ConfirmRetrieval();
            storageStockHud?.Confirm(aimedRack, aimedBay, "Carton retrieved");
        }
        return true;
    }

    // Place one unit and discard the carton as soon as its last unit is stocked.
    void StockHeldCarton()
    {
        SetFeedback(aimedShelf.StockOne(heldBox, aimedPoint));
        if (heldBox.Units == 0)
        {
            Destroy(heldBox.gameObject);
            ClearCarry();
            message = "";
            return;
        }
        heldStockHud?.Show(heldBox);
    }

    // Store the entire carton with its remaining contents and release the carry state.
    void StoreHeldCarton()
    {
        if (!aimedRack.TryStore(heldBox, aimedBay))
        {
            SetFeedback("This storage tier already has a carton.");
            return;
        }

        ClearCarry();
        SetFeedback("");
        storageStockHud?.Confirm(aimedRack, aimedBay, "Carton stored");
    }

    // End the carry animation and clear the HUD once the carton leaves the player's hands.
    void ClearCarry()
    {
        stockingHeld = false;
        heldBox = null;
        heldStockHud?.Show(null);
        characterAnimation?.EndCarry();
    }

    // Keep action feedback visible briefly without replacing the current target prompt.
    void SetFeedback(string text)
    {
        feedback = text;
        feedbackUntil = Time.unscaledTime + 1.8f;
    }

    // F releases the box only when the route and destination are clear.
    public void TryDrop()
    {
        if (heldBox == null)
        {
            return;
        }
        Vector3 dropPosition = transform.position + transform.forward * .85f + Vector3.up;
        Quaternion dropRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBox.CarryRotation;
        // Check the route as well as the destination to prevent dropping through a wall.
        Vector3 route = dropPosition - viewCamera.transform.position;
        if (TryGetWorldHit(new Ray(viewCamera.transform.position, route.normalized), route.magnitude, out _)
            || !heldBox.CanDrop(dropPosition, dropRotation, transform))
        {
            SetFeedback("Move away from the shelf or wall to drop");
            return;
        }
        heldBox.Drop(dropPosition, dropRotation);
        ClearCarry();
        SetFeedback("");
    }

    // Body collision must never block the player's own pickup or drop ray.
    bool TryGetWorldHit(Ray ray, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool found = false;
        float nearestDistance = distance;
        foreach (RaycastHit hit in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }
            if (hit.distance <= nearestDistance)
            {
                nearest = hit;
                nearestDistance = hit.distance;
                found = true;
            }
        }
        return found;
    }

    // Keep the control hint separate from the centre aiming dot.
    void OnGUI()
    {
        string hint = Time.unscaledTime < feedbackUntil && !string.IsNullOrEmpty(feedback) ? feedback : message;
        if (dayReportOpen || MenuOpen)
        {
            return;
        }
        if (string.IsNullOrEmpty(hint))
        {
            return;
        }
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(0f, Screen.height - 65f, Screen.width, 30f), hint, style);
    }

    // The anchor belongs to the camera and needs explicit cleanup with the player.
    void OnDestroy()
    {
        if (heldBox != null && holdAnchor != null)
        {
            heldBox.Drop(holdAnchor.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBox.CarryRotation);
        }
        if (holdAnchor != null)
        {
            Destroy(holdAnchor.gameObject);
        }
    }
}
