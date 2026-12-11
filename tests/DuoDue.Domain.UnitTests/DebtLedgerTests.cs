namespace DuoDue.Domain.UnitTests;

[TestClass]
public sealed class DebtLedgerTests
{
    private static readonly DateTime RecordedAt = new(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void RecordExpense_WhenEffroPays_ReportsSebOwesEffro()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6.25m);
    }

    [TestMethod]
    public void RecordExpense_WhenSebPays_ReportsEffroOwesSeb()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Seb, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 6.25m);
    }

    [TestMethod]
    public void RecordExpenses_WhenSameParticipantPaysMultipleTimes_AggregatesTheDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.50m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 7.50m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 10m);
    }

    [TestMethod]
    public void RecordExpenses_WhenBothParticipantsPay_CalculatesNetDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Utilities", 8m, Participant.Seb, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6m);
    }

    [TestMethod]
    public void RecordExpenses_WithEqualAmountsAndOppositePayers_ReportsNoDebt()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("First expense", 12.50m, Participant.Effro, RecordedAt);
        ledger.RecordExpense("Second expense", 12.50m, Participant.Seb, RecordedAt);

        Assert.IsNull(ledger.CurrentDebt);
    }

    [TestMethod]
    public void RecordSettlement_ReducesDebtAndRetainsPaymentDetails()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        var settlement = ledger.RecordSettlement(Participant.Seb, Participant.Effro, 7.25m, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 2.75m);
        Assert.AreEqual(Participant.Seb, settlement.PaidBy);
        Assert.AreEqual(Participant.Effro, settlement.PaidTo);
        Assert.AreEqual(7.25m, settlement.Amount);
        Assert.AreSame(settlement, ledger.Entries[1]);
    }

    [TestMethod]
    public void RecordSettlement_WhenDebtIsFullyPaid_ReportsNoDebt()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 10m, RecordedAt);

        Assert.IsNull(ledger.CurrentDebt);
    }

    [TestMethod]
    public void RecordSettlement_WhenPaymentExceedsDebt_ReversesDebtDirection()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 20m, Participant.Effro, RecordedAt);

        ledger.RecordSettlement(Participant.Seb, Participant.Effro, 12.50m, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 2.50m);
    }

    [TestMethod]
    public void RestoredLedger_UsesStoredDebtSnapshotForSubsequentEntries()
    {
        LedgerEntry[] history =
        [
            new Expense("Groceries", 20m, Participant.Effro, RecordedAt),
            new Settlement(Participant.Seb, Participant.Effro, 7.25m, RecordedAt)
        ];
        var ledger = new DebtLedger(history, new Debt(Participant.Seb, Participant.Effro, 12.75m));

        ledger.RecordExpense("Coffee", 2.75m, Participant.Seb, RecordedAt);

        Assert.AreEqual(3, ledger.Entries.Count);
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 11.37m);
    }

    [TestMethod]
    public void UpdateExpense_ChangesItsContributionAndPreservesItsIdentityAndRecordedTime()
    {
        var ledger = new DebtLedger();
        var original = ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(original.Id, "Groceries corrected", 6m, Participant.Seb);

        Assert.IsNotNull(updated);
        Assert.AreEqual(original.Id, updated.Id);
        Assert.AreEqual(RecordedAt, updated.RecordedAt);
        Assert.AreEqual("Groceries corrected", updated.Description);
        AssertDebt(ledger.CurrentDebt, Participant.Effro, Participant.Seb, 3m);
    }

    [TestMethod]
    public void RemoveExpense_ReversesItsContributionAndRemovesItFromHistory()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);
        var expense = ledger.RecordExpense("Utilities", 10m, Participant.Seb, RecordedAt);

        var removed = ledger.RemoveExpense(expense.Id);

        Assert.IsTrue(removed);
        Assert.AreEqual(1, ledger.Entries.Count);
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 5m);
    }

    [TestMethod]
    public void UpdateExpense_WhenIdDoesNotIdentifyAnExpense_DoesNotChangeLedger()
    {
        var ledger = new DebtLedger();
        ledger.RecordExpense("Groceries", 10m, Participant.Effro, RecordedAt);

        var updated = ledger.UpdateExpense(Guid.NewGuid(), "Updated", 5m, Participant.Seb);

        Assert.IsNull(updated);
        Assert.AreEqual(1, ledger.Entries.Count);
        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 5m);
    }

    [TestMethod]
    public void RecordExpense_WithOddCentAmount_RoundsHalfShareAwayFromZero()
    {
        var ledger = new DebtLedger();

        ledger.RecordExpense("Groceries", 12.51m, Participant.Effro, RecordedAt);

        AssertDebt(ledger.CurrentDebt, Participant.Seb, Participant.Effro, 6.26m);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void Expense_RejectsMissingDescription(string? description)
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Expense(description!, 1m, Participant.Effro, RecordedAt));
    }

    [TestMethod]
    public void Expense_RejectsDescriptionLongerThan50Characters()
    {
        var description = new string('x', 51);

        Assert.ThrowsExactly<ArgumentException>(() => new Expense(description, 1m, Participant.Effro, RecordedAt));
    }

    [TestMethod]
    public void Expense_RejectsZeroAmount()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Expense("Groceries", 0m, Participant.Effro, RecordedAt));
    }

    [TestMethod]
    public void Expense_RejectsNegativeAmount()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Expense("Groceries", -1m, Participant.Effro, RecordedAt));
    }

    [TestMethod]
    public void Expense_RejectsAmountWithMoreThanTwoDecimalPlaces()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Expense("Groceries", 1.001m, Participant.Effro, RecordedAt));
    }

    [TestMethod]
    public void RecordExpense_WithInvalidEntry_DoesNotChangeLedger()
    {
        var ledger = new DebtLedger();

        Assert.ThrowsExactly<ArgumentException>(() => ledger.RecordExpense("", 10m, Participant.Effro, RecordedAt));

        Assert.AreEqual(0, ledger.Entries.Count);
        Assert.IsNull(ledger.CurrentDebt);
    }

    private static void AssertDebt(Debt? actual, Participant owedBy, Participant owedTo, decimal amount)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(owedBy, actual.OwedBy);
        Assert.AreEqual(owedTo, actual.OwedTo);
        Assert.AreEqual(amount, actual.Amount);
    }
}
