using System.Collections.ObjectModel;

namespace DuoDue.Domain;

public sealed class DebtLedger
{
    private readonly List<Expense> expenses = [];
    private readonly List<Settlement> settlements = [];
    private readonly ReadOnlyCollection<Expense> readOnlyExpenses;
    private readonly ReadOnlyCollection<Settlement> readOnlySettlements;
    private decimal balance;

    public DebtLedger()
        : this(Array.Empty<Expense>(), Array.Empty<Settlement>(), null)
    {
    }

    public DebtLedger(IEnumerable<Expense> expenses, IEnumerable<Settlement> settlements, Debt? currentDebt)
    {
        ArgumentNullException.ThrowIfNull(expenses);
        ArgumentNullException.ThrowIfNull(settlements);

        var restoredExpenses = expenses.ToList();
        if (restoredExpenses.Any(expense => expense is null))
        {
            throw new ArgumentException("The expense history cannot contain null expenses.", nameof(expenses));
        }

        var restoredSettlements = settlements.ToList();
        if (restoredSettlements.Any(settlement => settlement is null))
        {
            throw new ArgumentException("The settlement history cannot contain null settlements.", nameof(settlements));
        }

        this.expenses.AddRange(restoredExpenses);
        this.settlements.AddRange(restoredSettlements);
        balance = currentDebt switch
        {
            { OwedTo: Participant.Effro } => currentDebt.Amount,
            { OwedTo: Participant.Seb } => -currentDebt.Amount,
            _ => 0m
        };
        readOnlyExpenses = this.expenses.AsReadOnly();
        readOnlySettlements = this.settlements.AsReadOnly();
    }

    public IReadOnlyList<Expense> Expenses => readOnlyExpenses;

    public IReadOnlyList<Settlement> Settlements => readOnlySettlements;

    public Debt? CurrentDebt => balance switch
    {
        > 0 => new Debt(Participant.Seb, Participant.Effro, balance),
        < 0 => new Debt(Participant.Effro, Participant.Seb, -balance),
        _ => null
    };

    public Expense RecordExpense(string description, decimal amount, Participant paidBy, DateTime recordedAt)
    {
        var expense = new Expense(description, amount, paidBy, recordedAt);

        expenses.Add(expense);
        balance += GetExpenseContribution(expense);

        return expense;
    }

    public Settlement RecordSettlement(Participant paidBy, Participant paidTo, decimal amount, DateTime recordedAt)
    {
        var settlement = new Settlement(paidBy, paidTo, amount, recordedAt);
        var updatedBalance = paidTo == Participant.Effro ? balance - amount : balance + amount;

        settlements.Add(settlement);
        foreach (var (expense, index) in expenses
                     .Select((expense, index) => (expense, index))
                     .Where(item => item.expense.SettlementId is null)
                     .ToArray())
        {
            expenses[index] = expense.AssociateWithSettlement(settlement.Id);
        }

        balance = updatedBalance;

        return settlement;
    }

    public Expense? UpdateExpense(Guid id, string description, decimal amount, Participant paidBy)
    {
        var previousExpense = expenses
            .Where(expense => expense.Id == id && expense.SettlementId is null)
            .FirstOrDefault();
        if (previousExpense is null)
        {
            return null;
        }

        var index = expenses.IndexOf(previousExpense);
        var updatedExpense = new Expense(description, amount, paidBy, previousExpense.RecordedAt, id);

        expenses[index] = updatedExpense;
        balance += GetExpenseContribution(updatedExpense) - GetExpenseContribution(previousExpense);

        return updatedExpense;
    }

    public bool RemoveExpense(Guid id)
    {
        var expense = expenses
            .Where(candidate => candidate.Id == id && candidate.SettlementId is null)
            .FirstOrDefault();
        if (expense is null)
        {
            return false;
        }

        balance -= GetExpenseContribution(expense);
        expenses.Remove(expense);

        return true;
    }

    private static decimal GetExpenseContribution(Expense expense)
    {
        var halfAmount = decimal.Round(expense.Amount / 2m, 2, MidpointRounding.AwayFromZero);
        return expense.PaidBy == Participant.Effro ? halfAmount : -halfAmount;
    }
}
