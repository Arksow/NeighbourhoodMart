using UnityEngine;
using UnityEngine.SceneManagement;

// Run the preparation, trading, report and ending states of a store run.
[DefaultExecutionOrder(50)]
public sealed class StoreDayFlow : MonoBehaviour
{
    enum State { Preparing, Open, Report, Finished }

    const int DaysPerWeek = 7;

    [SerializeField] DayNightCycle clock;
    [SerializeField] StockOrderingTerminal economy;
    [SerializeField] ShopRating rating;
    [SerializeField] CustomerSpawner customers;
    [SerializeField] CheckoutCounter checkout;
    [SerializeField] StoreHoursSign sign;
    [SerializeField] Transform uiRoot;
    [SerializeField, Range(.1f, 5f)] float winningRating = 5f;
    [SerializeField, Min(0), Tooltip("Rent in cents, collected at the end of each in-game week.")]
    int weeklyRentCents = 20000;

    State state;
    StoreDayReport report;
    PlayerInteraction player;
    int day = 1;
    int visitors;
    int missingProducts;
    int overpricedProducts;
    int salesAtDawn;
    int stockCostsAtDawn;
    int unlockCostsAtDawn;
    int checkoutsAtDawn;
    float previousTimeScale;

    public bool IsOpen => state == State.Open;
    public bool HasReport => state == State.Report || state == State.Finished;

    // Build the report with the other UI and start the first morning closed.
    void Start()
    {
        player = FindAnyObjectByType<PlayerInteraction>();
        report = new StoreDayReport(uiRoot);
        PrepareMorning();
    }

    void Update()
    {
        CheckDayEnd(IsOpen && clock.HasReachedClosingTime);
    }

    // Handle scheduled and early closing through the same rent and report calculations.
    void CheckDayEnd(bool closing)
    {
        if (HasReport)
        {
            return;
        }
        int rent = closing && day % DaysPerWeek == 0 ? weeklyRentCents : 0;
        if (rent > 0)
        {
            economy.PayRent(rent);
        }

        if (economy.CashBalance <= StockOrderingTerminal.BankruptcyBalance)
        {
            EndDay("Store closed for good", $"Your balance reached {StockOrderingMenu.Money(StockOrderingTerminal.BankruptcyBalance)}.", true, rent);
        }
        else if (IsOpen && rating.Stars >= winningRating)
        {
            EndDay("You won!", $"Your store reached {winningRating:0.0} stars.", true, rent);
        }
        else if (closing)
        {
            EndDay("END OF DAY", "", false, rent);
        }
    }

    // Use the sign to open for the day or end trading early.
    public void ToggleStore()
    {
        if (IsOpen)
        {
            CheckDayEnd(true);
        }
        else
        {
            OpenStore();
        }
    }

    // Start trading after the morning preparation period.
    public void OpenStore()
    {
        if (state != State.Preparing || economy.CashBalance <= StockOrderingTerminal.BankruptcyBalance)
        {
            return;
        }
        state = State.Open;
        sign.ShowOpen(true);
        clock.SetTrading(true);
    }

    // Count actual store visits and unavailable product requests during trading.
    public void RecordVisit()
    {
        if (IsOpen) visitors++;
    }

    public void RecordMissingProduct()
    {
        if (IsOpen) missingProducts++;
    }

    // Count each rejected product. The same shopper affects the rating only once per visit.
    public void RecordOverpricedProduct(bool firstComplaint)
    {
        if (!IsOpen)
        {
            return;
        }
        overpricedProducts++;
        if (firstComplaint)
        {
            rating.AdjustTenths(-1);
        }
    }

    // Close the storefront, release unfinished orders and pause on the day's totals.
    void EndDay(string title, string detail, bool final, int rent)
    {
        state = final ? State.Finished : State.Report;
        clock.SetTrading(false);
        sign.ShowOpen(false);
        customers.CloseStore();
        player.SetDayReportOpen(true);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        report.Show(day, title, detail, visitors, checkout.CompletedCheckouts - checkoutsAtDawn,
            missingProducts, overpricedProducts, economy.CheckoutIncome - salesAtDawn, economy.StockCosts - stockCostsAtDawn,
            economy.UnlockCosts - unlockCostsAtDawn, rent, final ? "Restart" : "Continue", final ? Restart : Continue);
    }

    // Carry cash, inventory and rating forward while resetting the daily counters.
    void PrepareMorning()
    {
        state = State.Preparing;
        visitors = 0;
        missingProducts = 0;
        overpricedProducts = 0;
        salesAtDawn = economy.CheckoutIncome;
        stockCostsAtDawn = economy.StockCosts;
        unlockCostsAtDawn = economy.UnlockCosts;
        checkoutsAtDawn = checkout.CompletedCheckouts;
        clock.PrepareDay(day);
        sign.ShowOpen(false);
    }

    void Continue()
    {
        if (state != State.Report)
        {
            return;
        }
        day++;
        PrepareMorning();
        report.Hide();
        player.SetDayReportOpen(false);
        Time.timeScale = previousTimeScale;
    }

    // A terminal result offers a fresh run from the same gameplay scene.
    void Restart()
    {
        if (state == State.Finished)
        {
            Time.timeScale = previousTimeScale;
            SceneManager.LoadScene(gameObject.scene.name);
        }
    }

    // A paused report must not leave the next scene frozen when this object unloads.
    void OnDestroy()
    {
        if (HasReport && Time.timeScale == 0f)
        {
            Time.timeScale = previousTimeScale;
        }
    }
}
