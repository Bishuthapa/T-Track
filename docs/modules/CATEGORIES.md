# Categories & Tags

**Status:** add, edit, move, archive, merge and tags are built (Phase 2, 2026-12-30). Renaming and deleting tags, colour and icon, and drag to reorder are still to do.

Tags are stored per entry (`money.TransactionTag`), not in a household-wide tag table, so a tag used only on someone's Private money is never suggested to anyone else. At most 10 per entry, 30 characters each. `GET /tags?q=` lists those on entries the caller sees in full.

Built so far: merging is for the household owner, and moves every member's entries, private ones and those of archived subcategories included. Entry counts include only entries the person asking can see. The `bank-fees` category can be renamed but not archived or merged away. There are no budget lines to move yet (Phase 3).

## Decisions (owner, pending)

| # | Decision |
|---|---|
| D1 | Two levels max (parent → child). Transactions may use either level. |
| D2 | Separate Income and Expense trees. |
| D3 | Seeded when a household is created (`IsSystem = true`, still editable/archivable). Households from before Phase 1 get the list the first time it is needed. The fee category carries `SystemKey = 'bank-fees'`, so transfers find it even after a rename. |
| D4 | Archive, never delete, once used. **Merge** moves all transactions/budget lines from A to B, then archives A. |
| D5 | Tags are flat, free-form, many per transaction. |

## Seed list

**Expense:** Housing (Rent, Repairs) · Utilities (Electricity/NEA, Water/KUKL, Gas, Internet, Mobile recharge) · Food (Groceries, Restaurants, Snacks/Tea) · Transport (Fuel, Bus/Taxi/Pathao, Vehicle maintenance) · Health (Medicine, Doctor, Insurance) · Education (Fees, Books, Courses) · Shopping (Clothes, Electronics, Household) · Family (Family support, Gifts) · Festivals (Dashain, Tihar, Other festivals) · Entertainment (Subscriptions, Movies, Travel) · Finance (Bank & wallet fees, Interest paid, Tax) · Other.

**Income:** Salary · Freelance/Business · Interest & Dividends · Remittance received · Gifts received · Refunds · Other income.

## API (`/api/v1/categories`, `/api/v1/tags`)
CRUD + `POST /categories/{id}/archive`, `POST /categories/{id}/merge-into/{targetId}`; `GET /tags?q=`, `PUT /tags/{id}`, `DELETE /tags/{id}` (removes from transactions).

## Screens
Categories page: two trees (Income / Expense), drag to reorder or re-parent, colour + icon picker, usage count, archive/merge actions.

## Tests
Depth > 2 rejected; kind mismatch rejected; merge moves every transaction and budget line; archived category hidden from picker but kept in reports.
