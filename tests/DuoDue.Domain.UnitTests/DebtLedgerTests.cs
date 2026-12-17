namespace DuoDue.Domain.UnitTests;

[TestFixture]
public sealed class DebtLedgerTests
{
    private static readonly DateTime RecordedAt = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public void RecordExpense_WhenEffroPays_ReportsSebOwesEffro()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6.25m);
    }

    [Test]
    public void RecordExpense_WhenSebPays_ReportsEffroOwesSeb()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Seb, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 6.25m);
    }

    [Test]
    public void RecordExpenses_WhenSameParticipantPaysMultipleTimes_AggregatesTheDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 7.50m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 10m);
    }

    [Test]
    public void RecordExpenses_WhenBothParticipantsPay_CalculatesNetDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 8m, Participant.Seb, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6m);
    }

    [Test]
    public void RecordExpenses_WithEqualAmountsAndOppositePayers_ReportsNoDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("First expense", 12.50m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Second expense", 12.50m, Participant.Seb, RecordedAt);

        Assert.That(ledger.CurrentDebt, Is.Null);
    }

    [Test]
    public void RecordSettlement_WhenDebtExists_ReducesDebtAndRetainsPaymentDetails()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        var settlement = ledger.RecordSettlement(Participant.Seb, Participant.Effro, 7.25m, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 2.75m);
        Assert.That(settlement.PaidBy, Is.EqualTo(Participant.Seb));
        Assert.That(settlement.PaidTo, Is.EqualTo(Participant.Effro));
        Assert.That(settlement.Amount, Is.EqualTo(7.25m));
        Assert.That(settlement.Date, Is.EqualTo(RecordedAt));
        Assert.That(ledger.Settlements, Is.EqualTo(new[] { settlement }));
        Assert.That(ledger.Expenses[0].SettlementId, Is.EqualTo(settlement.Id));
    }

    [Test]
    public void RecordSettlement_WhenDebtIsFullyPaid_ReportsNoDebt()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 10m, RecordedAt);

        Assert.That(ledger.CurrentDebt, Is.Null);
    }

    [Test]
    public void RecordSettlement_WhenPaymentExceedsDebt_ReversesDebtDirection()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 12.50m, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 2.50m);
    }

    [Test]
    public void DebtLedger_WhenRestoredWithDebtSnapshot_UsesSnapshotForSubsequentEntries()
    {
        var settlement = new Settlement(Participant.Seb, Participant.Effro, 7.25m, RecordedAt);
        Expense[] expenses =
        [
            new Expense("Groceries", 20m, Participant.Effro, RecordedAt, settlementId: settlement.Id)
        ];
        var ledger = new DebtLedger(expenses, [settlement], new Debt(Participant.Seb, Participant.Effro, 12.75m));

        ledger.RecordExpense("Coffee", 2.75m, Participant.Seb, RecordedAt);

        Assert.That(ledger.Expenses.Count, Is.EqualTo(2));
        Assert.That(ledger.Settlements.Count, Is.EqualTo(1));
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 11.37m);
    }

    [Test]
    public void UpdateExpense_WhenExpenseExists_ChangesContributionAndPreservesIdentityAndRecordedTime()
    {
        var ledger = new DebtLedger();
        var original = ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(original.Id, "Groceries corrected", 6m, Participant.Seb);

        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.Id, Is.EqualTo(original.Id));
        Assert.That(updated.RecordedAt, Is.EqualTo(RecordedAt));
        Assert.That(updated.Description, Is.EqualTo("Groceries corrected"));
        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 3m);
    }

    [Test]
    public void RemoveExpense_WhenExpenseExists_ReversesContributionAndRemovesItFromHistory()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);
        var expense = ledger.RecordExpense("Utilities", 10m, Participant.Seb, RecordedAt);

        var removed = ledger.RemoveExpense(expense.Id);

        Assert.That(removed, Is.True);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 5m);
    }

    [Test]
    public void UpdateExpense_WhenIdDoesNotIdentifyAnExpense_DoesNotChangeLedger()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(Guid.NewGuid(), "Updated", 5m, Participant.Seb);

        Assert.That(updated, Is.Null);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 5m);
    }

    [Test]
    public void UpdateExpense_WhenExpenseIsSettled_DoesNotChangeExpenseOrDebt()
    {
        var ledger = new DebtLedger();
        var expense = ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);
        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 5m, RecordedAt);

        var updated = ledger.UpdateExpense(expense.Id, "Corrected", 6m, Participant.Seb);

        Assert.That(updated, Is.Null);
        Assert.That(ledger.Expenses[0].Description, Is.EqualTo("Groceries"));
        Assert.That(ledger.CurrentDebt, Is.Null);
    }

    [Test]
    public void RemoveExpense_WhenExpenseIsSettled_DoesNotChangeExpenseOrDebt()
    {
        var ledger = new DebtLedger();
        var expense = ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);
        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 5m, RecordedAt);

        var removed = ledger.RemoveExpense(expense.Id);

        Assert.That(removed, Is.False);
        Assert.That(ledger.Expenses.Count, Is.EqualTo(1));
        Assert.That(ledger.Expenses[0].SettlementId, Is.Not.Null);
        Assert.That(ledger.CurrentDebt, Is.Null);
    }

    [Test]
    public void RecordExpense_WithOddCentAmount_RoundsHalfShareAwayFromZero()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.51m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6.26m);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Expense_WhenDescriptionIsMissing_ThrowsArgumentException(string? description)
    {
        Assert.That(
            () => new Expense(description!, 1m, Participant.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void Expense_WhenDescriptionExceeds50Characters_ThrowsArgumentException()
    {
        var description = new string('x', 51);

        Assert.That(() => new Expense(description, 1m, Participant.Effro, RecordedAt), Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void Expense_WhenAmountIsZero_ThrowsArgumentOutOfRangeException()
    {
        Assert.That(
            () => new Expense("Groceries", 0m, Participant.Effro, RecordedAt),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Expense_WhenAmountIsNegative_ThrowsArgumentOutOfRangeException()
    {
        Assert.That(
            () => new Expense("Groceries", -1m, Participant.Effro, RecordedAt),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Expense_WhenAmountHasMoreThanTwoDecimalPlaces_ThrowsArgumentException()
    {
        Assert.That(
            () => new Expense("Groceries", 1.001m, Participant.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());
    }

    [Test]
    public void RecordExpense_WhenEntryIsInvalid_ThrowsAndPreservesLedger()
    {
        var ledger = new DebtLedger();

        Assert.That(
            () => ledger.RecordExpense("", 10m, Participant.Effro, RecordedAt),
            Throws.TypeOf<ArgumentException>());

        Assert.That(ledger.Expenses.Count, Is.Zero);
        Assert.That(ledger.CurrentDebt, Is.Null);
    }

    private static void AssertDebt(Debt? actual, Participant owedBy, Participant owedTo, decimal amount)
    {
        Assert.That(actual, Is.Not.Null);
        Assert.That(actual!.OwedBy, Is.EqualTo(owedBy));
        Assert.That(actual.OwedTo, Is.EqualTo(owedTo));
        Assert.That(actual.Amount, Is.EqualTo(amount));
    }
}
