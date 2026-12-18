# Use cases

## Summary

Small mobile appto track expenses and debts between two users (Effro and Seb). This allows users to view their current debt towards the other user, add expenses and settle the current debt.

## Debt accounting

* The (rounded to two decimals) half of the amount of each expense is owed to the participant who paid for it. 
* A settlement records the payer and recipient and adjusts the balance by its full amount.
* The ledger retains its entry history and running debt snapshot, so a loaded ledger can continue being updated without recalculating debt from its history.

### Use case 1: Add an expense

#### Summary

As a user, I want to add an expense so the debt among users gets updated and the expense is tracked for later reference.

#### Acceptance criteria

* The user can add an expense description and amount
* Both the description and amount are required fields
* The description is a text field with a maximum length of 50 characters
* The amount is a positive number using a decimal point as a separator with two decimal places

### Use case 2: View current debt

### Summary

As a user, I want to see the current debt towards the other user so I can know how much I owe or am owed.

#### Acceptance criteria

* Only the debt from one user to the other is shown (e.g. "Effro owes Seb 10 EUR" or "Seb owes Effro 5 EUR")
* When the debt has been settled or there is no debt, the "No debt" message is shown

### Use case 3: Settle debt

### Summary

As a user, I want to settle the current debt towards the other user so that the debt is cleared and both users are up to date.

#### Acceptance criteria

* Each user can settle the debt by clicking a single "Settle debt" button
* Upon settling the debt, the debt amount is updated to reflect the settlement
* The settlement is recorded separately from expenses with the payer, recipient and amount
* The "Settle debt" button is only shown when there is a debt to settle

### Use case 4: View unsettled expenses

### Summary

As a user, I want to see the list of unsettled expenses so I can track the history of expenses and debts.

#### Acceptance criteria

* Unsettled expenses are shown in two separate lists, one for each user
* The lists of unsettled expenses are shown by default, but can be toggled to be shown or hidden
* Expenses are shown in a table format with the following columns in this order: description, amount, update icon and delete icon
* Expenses are ordered by date, with the most recent expense shown first

### Use case 5: Edit and delete unsettled expenses

### Summary

As a user, I want to be able to edit or remove unsettled expenses from the list so I can correct mistakes or remove outdated entries.

#### Acceptance criteria

* The user can only edit or delete unsettled expenses
* The user can edit an unsettled expense by clicking an "Edit" icon in the unsettled expenses list
* The user can delete an unsettled expense by clicking a "Delete" icon in the unsettled expenses list

### Use case 6: View settled expenses

### Summary

As a user, I want to see the list of settled expenses so I can track the history of expenses and debts.

#### Acceptance criteria

* Settled expenses are shown in two separate lists, one for each user
* The lists of settled expenses are not shown by default, but can be toggled to be shown or hidden
* Expenses are shown in a table format with the following columns in this order: Description, Amount and Settled on
* The date and time format used for the "Settled on" field is "DD/MM/YY HH:mm"
* Expenses are ordered by date, with the most recent expense shown first

### Use case 7: View settlements

### Summary

As a user, I want to see the list of settlements so I can track the history of payments and debts.

#### Acceptance criteria

* Settlements are shown in a single list for both users, separate from the expense lists
* The settlements list is not shown by default, but can be toggled to be shown or hidden
* Settlements are shown in a table format with the following columns in this order: Description, Amount and Date
* The Description field either shows: "Effro settled debt" or "Seb settled debt"
* The date and time format used for the "Date" field is "DD/MM/YY HH:mm"
* Settlements are ordered by date, with the most recent expense shown first
