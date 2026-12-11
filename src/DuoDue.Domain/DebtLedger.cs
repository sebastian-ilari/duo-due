using System.Collections.ObjectModel;

namespace DuoDue.Domain;

public sealed class DebtLedger
{
    private readonly List<LedgerEntry> entries = [];
    private readonly ReadOnlyCollection<LedgerEntry> readOnlyEntries;
    private decimal balance;

    public DebtLedger()
        : this(Array.Empty<LedgerEntry>(), null)
    {
    }

    public DebtLedger(IEnumerable<LedgerEntry> entries, Debt? currentDebt)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var restoredEntries = entries.ToList();
        if (restoredEntries.Any(entry => entry is null))
        {
            throw new ArgumentException("The ledger history cannot contain null entries.", nameof(entries));
        }

        this.entries.AddRange(restoredEntries);
        balance = currentDebt switch
        {
            { OwedTo: Participant.Effro } => currentDebt.Amount,
            { OwedTo: Participant.Seb } => -currentDebt.Amount,
            _ => 0m
        };
        readOnlyEntries = this.entries.AsReadOnly();
    }

    /// <summary>The retained history and the current debt balance, updated as entries are recorded.</summary>
    public IReadOnlyList<LedgerEntry> Entries => readOnlyEntries;

    public Debt? CurrentDebt => balance switch
    {
        > 0 => new Debt(Participant.Seb, Participant.Effro, balance),
        < 0 => new Debt(Participant.Effro, Participant.Seb, -balance),
        _ => null
    };

    public Expense RecordExpense(string description, decimal amount, Participant paidBy, DateTime recordedAt)
    {
        var expense = new Expense(description, amount, paidBy, recordedAt);
        var updatedBalance = paidBy == Participant.Effro ? balance + amount : balance - amount;

        entries.Add(expense);
        balance = updatedBalance;

        return expense;
    }

    public Settlement RecordSettlement(Participant paidBy, Participant paidTo, decimal amount, DateTime recordedAt)
    {
        var settlement = new Settlement(paidBy, paidTo, amount, recordedAt);
        var updatedBalance = paidTo == Participant.Effro ? balance - amount : balance + amount;

        entries.Add(settlement);
        balance = updatedBalance;

        return settlement;
    }

    public Expense? UpdateExpense(Guid id, string description, decimal amount, Participant paidBy)
    {
        var index = entries.FindIndex(entry => entry.Id == id && entry is Expense);
        if (index < 0)
        {
            return null;
        }

        var previousExpense = (Expense)entries[index];
        var updatedExpense = new Expense(description, amount, paidBy, previousExpense.RecordedAt, id);
        var previousContribution = previousExpense.PaidBy == Participant.Effro
            ? previousExpense.Amount
            : -previousExpense.Amount;
        var updatedContribution = updatedExpense.PaidBy == Participant.Effro
            ? updatedExpense.Amount
            : -updatedExpense.Amount;

        entries[index] = updatedExpense;
        balance += updatedContribution - previousContribution;

        return updatedExpense;
    }

    public bool RemoveExpense(Guid id)
    {
        var index = entries.FindIndex(entry => entry.Id == id && entry is Expense);
        if (index < 0)
        {
            return false;
        }

        var expense = (Expense)entries[index];
        balance -= expense.PaidBy == Participant.Effro ? expense.Amount : -expense.Amount;
        entries.RemoveAt(index);

        return true;
    }
}
