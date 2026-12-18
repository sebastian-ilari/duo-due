namespace DuoDue.Domain.UnitTests;

[TestFixture]
public sealed class LedgerTests
{
    private static readonly DateTime RecordedAt = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public void RecordExpense_WhenEffroPays_ReportsSebOwesEffro()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("Groceries", 12.50m, User.Effro, RecordedAt);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 6.25m);
    }

    [Test]
    public void RecordExpense_WhenSebPays_ReportsEffroOwesSeb()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("Groceries", 12.50m, User.Seb, RecordedAt);

        AssertBalance(ledger.Balance, User.Effro, User.Seb, 6.25m);
    }

    [Test]
    public void RecordExpenses_WhenSameUserPaysMultipleTimes_AggregatesTheBalance()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("Groceries", 12.50m, User.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 7.50m, User.Effro, RecordedAt);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 10m);
    }

    [Test]
    public void RecordExpenses_WhenBothUsersPay_CalculatesNetBalance()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("Groceries", 20m, User.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 8m, User.Seb, RecordedAt);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 6m);
    }

    [Test]
    public void RecordExpenses_WithEqualAmountsAndOppositePayers_ReportsNoBalance()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("First expense", 12.50m, User.Effro, RecordedAt);
        ledger.RecordExpense("Second expense", 12.50m, User.Seb, RecordedAt);

        Assert.That(ledger.Balance, Is.Null);
    }

    [Test]
    public void RecordSettlement_WhenBalanceExists_ReducesBalanceAndRetainsPaymentDetails()
    {
        var ledger = new Ledger();
        ledger.RecordExpense("Groceries", 20m, User.Effro, RecordedAt);

        var settlement = ledger.RecordSettlement(User.Seb, User.Effro, 7.25m, RecordedAt);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 2.75m);
        Assert.That(settlement.PaidBy, Is.EqualTo(User.Seb));
        Assert.That(settlement.PaidTo, Is.EqualTo(User.Effro));
        Assert.That(settlement.Amount, Is.EqualTo(7.25m));
        Assert.That(settlement.Date, Is.EqualTo(RecordedAt));
        Assert.That(ledger.Settlements, Is.EqualTo(new[] { settlement }));
        Assert.That(ledger.Expenses[0].SettlementId, Is.EqualTo(settlement.Id));
    }

    [Test]
    public void RecordSettlement_WhenBalanceIsFullyPaid_ReportsNoBalance()
    {
        var ledger = new Ledger();
        ledger.RecordExpense("Groceries", 20m, User.Effro, RecordedAt);

        ledger.RecordSettlement(User.Seb, User.Effro, 10m, RecordedAt);

        Assert.That(ledger.Balance, Is.Null);
    }

    [Test]
    public void RecordSettlement_WhenPaymentExceedsBalance_ReversesBalanceDirection()
    {
        var ledger = new Ledger();
        ledger.RecordExpense("Groceries", 20m, User.Effro, RecordedAt);

        ledger.RecordSettlement(User.Seb, User.Effro, 12.50m, RecordedAt);

        AssertBalance(ledger.Balance, User.Effro, User.Seb, 2.50m);
    }

    [Test]
    public void Ledger_WhenRestoredFromHistory_CalculatesBalanceForSubsequentEntries()
    {
        var settlement = new Settlement(User.Seb, User.Effro, 7.25m, RecordedAt);
        Expense[] expenses =
        [
            new Expense("Groceries", 20m, User.Effro, RecordedAt, settlementId: settlement.Id)
        ];
        var ledger = new Ledger(expenses, [settlement]);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 2.75m);
        ledger.RecordExpense("Coffee", 2.75m, User.Seb, RecordedAt);

        Assert.That(ledger.Expenses.Count, Is.EqualTo(2));
        Assert.That(ledger.Settlements.Count, Is.EqualTo(1));
        AssertBalance(ledger.Balance, User.Seb, User.Effro, 1.37m);
    }

    [Test]
    public void UpdateExpense_WhenExpenseExists_ChangesContributionAndPreservesIdentityAndRecordedTime()
    {
        var ledger = new Ledger();
        var original = ledger.RecordExpense("Groceries", 10m, User.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(original.Id, "Groceries corrected", 6m, User.Seb);

        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Id, Is.EqualTo(original.Id));
        Assert.That(updated.RecordedAt, Is.EqualTo(RecordedAt));
        Assert.That(updated.Description, Is.EqualTo("Groceries corrected"));
        AssertBalance(ledger.Balance, User.Effro, User.Seb, 3m);
    }

    [Test]
    public void RemoveExpense_WhenExpenseExists_ReversesContributionAndRemovesItFromHistory()
    {
        var ledger = new Ledger();
        ledger.RecordExpense("Groceries", 10m, User.Effro, RecordedAt);
        var expense = ledger.RecordExpense("Utilities", 10m, User.Seb, RecordedAt);

        var removed = ledger.RemoveExpense(expense.Id);

        Assert.That(removed, Is.True);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        AssertBalance(ledger.Balance, User.Seb, User.Effro, 5m);
    }

    [Test]
    public void UpdateExpense_WhenIdDoesNotIdentifyAnExpense_DoesNotChangeLedger()
    {
        var ledger = new Ledger();
        ledger.RecordExpense("Groceries", 10m, User.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(Guid.NewGuid(), "Updated", 5m, User.Seb);

        Assert.That(updated, Is.Null);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        AssertBalance(ledger.Balance, User.Seb, User.Effro, 5m);
    }

    [Test]
    public void UpdateExpense_WhenExpenseIsSettled_DoesNotChangeExpenseOrBalance()
    {
        var ledger = new Ledger();
        var expense = ledger.RecordExpense("Groceries", 10m, User.Effro, RecordedAt);
        ledger.RecordSettlement(User.Seb, User.Effro, 5m, RecordedAt);

        var updated = ledger.UpdateExpense(expense.Id, "Corrected", 6m, User.Seb);

        Assert.That(updated, Is.Null);
        Assert.That(ledger.Expenses[0].Description, Is.EqualTo("Groceries"));
        Assert.That(ledger.Balance, Is.Null);
    }

    [Test]
    public void RemoveExpense_WhenExpenseIsSettled_DoesNotChangeExpenseOrBalance()
    {
        var ledger = new Ledger();
        var expense = ledger.RecordExpense("Groceries", 10m, User.Effro, RecordedAt);
        ledger.RecordSettlement(User.Seb, User.Effro, 5m, RecordedAt);

        var removed = ledger.RemoveExpense(expense.Id);

        Assert.That(removed, Is.False);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        Assert.That(ledger.Expenses[0].SettlementId, Is.Not.Null);
        Assert.That(ledger.Balance, Is.Null);
    }

    [Test]
    public void RecordExpense_WithOddCentAmount_RoundsHalfShareAwayFromZero()
    {
        var ledger = new Ledger();

        ledger.RecordExpense("Groceries", 12.51m, User.Effro, RecordedAt);

        AssertBalance(ledger.Balance, User.Seb, User.Effro, 6.26m);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Expense_WhenDescriptionIsMissing_ThrowsArgumentException(string? description)
    {
        Assert.That(
            () => new Expense(description!, 1m, User.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void Expense_WhenDescriptionExceeds50Characters_ThrowsArgumentException()
    {
        var description = new string('x', 51);

        Assert.That(() => new Expense(description, 1m, User.Effro, RecordedAt), Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void Expense_WhenAmountIsZero_ThrowsArgumentOutOfRangeException()
    {
        Assert.That(
            () => new Expense("Groceries", 0m, User.Effro, RecordedAt),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Expense_WhenAmountIsNegative_ThrowsArgumentOutOfRangeException()
    {
        Assert.That(
            () => new Expense("Groceries", -1m, User.Effro, RecordedAt),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Expense_WhenAmountHasMoreThanTwoDecimalPlaces_ThrowsArgumentException()
    {
        Assert.That(
            () => new Expense("Groceries", 1.001m, User.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void RecordExpense_WhenEntryIsInvalid_ThrowsAndPreservesLedger()
    {
        var ledger = new Ledger();

        Assert.That(
            () => ledger.RecordExpense("", 10m, User.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());

        Assert.That(ledger.Expenses.Count, Is.Zero);
        Assert.That(ledger.Balance, Is.Null);
    }

    private static void AssertBalance(Balance? actual, User owedBy, User owedTo, decimal amount)
    {
        Assert.That(actual, Is.Not.Null);
        Assert.That(actual!.OwedBy, Is.EqualTo(owedBy));
        Assert.That(actual.OwedTo, Is.EqualTo(owedTo));
        Assert.That(actual.Amount, Is.EqualTo(amount));
    }
}
