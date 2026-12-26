# Feature plan: Net worth entries and history

The feature will introduce **dated snapshots of a user's financial position**. Each snapshot will contain individual balances linked to existing asset and liability definitions.

This will support tracking both overall net worth and individual financial items over time.

## 1. Agreed requirements

| Requirement | Decision |
|---|---|
| Currency | PLN, with two decimal places |
| Entry frequency | One entry per calendar day |
| Entry date | Today or earlier, Europe/Warsaw timezone |
| Asset values | Zero or positive |
| Liability values | Zero or positive |
| Net worth | May be negative |
| Required balances | Every active definition, including zero balances |
| Initial values | Empty, with a **Copy previous balances** button |
| Editing | Allowed |
| Deleting entries | Allowed after confirmation |
| Definition removal | Archive by default, permanent deletion as a separate action |
| Definition renaming | Current name displayed throughout history |
| Reporting | History table, entry details and individual item filtering |
| Charts | Future release |

## 2. User experience

### 2.1. New entry page

Add a dedicated **New entry** page to the existing left navigation through [functionality.registry.ts](../NetWorthTracker.Spa/src/app/features/functionality.registry.ts).

Proposed navigation:

- Dashboard
- **New entry**
- Assets
- Liabilities
- History
- Settings

Proposed page layout:

```text
New entry
─────────────────────────────────────────────────

Date: [ 24.12.2026 📅 ]   [ Copy previous balances ]

ASSETS
─────────────────────────────────────────────────
Bank account                    [   15 000,00 ] PLN
Savings account                 [   50 000,00 ] PLN
Apartment                       [  650 000,00 ] PLN
Investments                     [   45 000,00 ] PLN

Total assets                        760 000,00 PLN

LIABILITIES
─────────────────────────────────────────────────
Mortgage                        [  320 000,00 ] PLN
Credit card                     [    2 500,00 ] PLN

Total liabilities                   322 500,00 PLN

─────────────────────────────────────────────────
NET WORTH                           437 500,00 PLN

                         [ Cancel ] [ Save entry ]
```

**Behavior:**

- Load the user's active definitions automatically.
- Default the date to today.
- Calculate totals immediately when values change.
- Clearly distinguish an empty field from an explicitly entered zero.
- Prevent saving until all required values are valid.
- Warn before abandoning unsaved changes.
- After saving, navigate to History and highlight the saved entry.

### 2.2. Copy previous balances

The button will copy balances from the closest earlier non-empty entry relative to the selected date.

- Match balances by definition ID, not name.
- Leave newly created definitions empty.
- Ignore archived and deleted definitions.
- Never copy balances from a future entry.
- Ask for confirmation before overwriting manually entered values.
- Disable the button when no earlier entry exists.

### 2.3. History page

Replace the existing placeholder in [history.page.ts](../NetWorthTracker.Spa/src/app/features/history/history.page.ts).

```text
History
─────────────────────────────────────────────────────────────

From: [01.01.2026]  To: [31.12.2026]

Show: [ All assets and liabilities ▼ ]

Date          Assets        Liabilities     Net worth    Actions
24.12.2026    760 000,00    322 500,00      437 500,00   ⋮
30.11.2026    748 000,00    325 000,00      423 000,00   ⋮
31.10.2026    735 000,00    327 000,00      408 000,00   ⋮

All amounts in PLN
```

Each entry will support:

- View details
- Edit
- Delete

The table will default to newest entries first and support date-range filtering and pagination.

#### Tracking an individual asset or liability

Selecting a definition will display its historical balances.

```text
Show: [ Asset — Savings account ▼ ]

Date                Balance
24.12.2026          50 000,00 PLN
30.11.2026          48 000,00 PLN
31.10.2026          45 000,00 PLN
30.09.2026          No data
```

Archived definitions will remain available in the history filter.

**Missing historical data must never be interpreted as a zero balance.**

### 2.4. Dashboard

Replace the mock values currently returned by [DataController.cs](../NetWorthTracker.Api/NetWorthTracker.Api/Controllers/DataController.cs) with calculations from the latest non-empty entry.

The dashboard will display:

- Total assets
- Total liabilities
- Net worth
- Financial position date
- Amounts in PLN instead of USD

When no entries exist, display an onboarding message directing the user to create definitions and record their first entry.

## 3. Managing asset and liability definitions

This is the most important part of preserving historical consistency.

### 3.1. Archive — recommended action

Introduce an archived state for financial definitions.

Archiving will:

- Remove the definition from new entry forms.
- Preserve all historical balances.
- Preserve historical totals.
- Allow historical entries containing the definition to be edited.
- Allow the definition to be restored.

Suggested confirmation:

> **Archive Mortgage?**
>
> This liability will no longer appear in new entries. Its existing balances and historical net worth calculations will be preserved.
>
> You can restore it at any time.
>
> [Cancel] [Archive]

Add a **Show archived** option to the existing Assets and Liabilities pages.

### 3.2. Permanent deletion

Permanent deletion must be a separate, explicitly destructive action.

Before displaying confirmation, the API should calculate the impact.

> **Permanently delete Mortgage?**
>
> This will permanently remove this liability and its recorded balances from **24 historical entries**.
>
> Your historical liabilities and net worth will be recalculated. **2 entries will become empty** and will be displayed as "No data".
>
> This action cannot be undone. Consider archiving instead.
>
> [Cancel] [Archive instead] [Delete permanently]

The operation must:

- Delete only balances belonging to that definition.
- Preserve other balances in affected entries.
- Recalculate historical totals.
- Preserve empty entry dates as **No data**.
- Execute atomically in a database transaction.

The backend must revalidate the deletion impact before execution, preventing an outdated confirmation from deleting newly recorded data.

### 3.3. Renaming and restoring

- Renaming updates the displayed name across all history.
- Restoring retains the original definition ID and historical continuity.
- Archived definitions should retain their unique names to avoid ambiguous restoration.
- Recreating a permanently deleted definition with the same name creates a new, independent history.

## 4. Database design

Introduce two new tables and extend the existing definitions table.

```mermaid
erDiagram
    USERS ||--o{ FINANCIAL_DEFINITIONS : owns
    USERS ||--o{ NET_WORTH_ENTRIES : owns
    NET_WORTH_ENTRIES ||--o{ NET_WORTH_ENTRY_VALUES : contains
    FINANCIAL_DEFINITIONS ||--o{ NET_WORTH_ENTRY_VALUES : identifies

    FINANCIAL_DEFINITIONS {
        bigint Id PK
        uuid UserId FK
        string Kind
        string Name
        string NameKey
        string Notes
        boolean IsArchived
    }

    NET_WORTH_ENTRIES {
        bigint Id PK
        uuid UserId FK
        date EntryDate
        timestamp CreatedAt
        timestamp UpdatedAt
    }

    NET_WORTH_ENTRY_VALUES {
        bigint EntryId PK,FK
        bigint DefinitionId PK,FK
        decimal Amount
    }
```

### `net_worth_entries`

| Column | Type | Description |
|---|---|---|
| Id | bigint | Stable entry identifier |
| UserId | uuid | Entry owner |
| EntryDate | date | Financial position date |
| CreatedAt | timestamptz | Creation timestamp |
| UpdatedAt | timestamptz | Last modification timestamp |

Unique constraint on `(UserId, EntryDate)`.

### `net_worth_entry_values`

| Column | Type | Description |
|---|---|---|
| EntryId | bigint | Reference to entry |
| DefinitionId | bigint | Reference to asset or liability |
| Amount | numeric(18,2) | Recorded PLN balance |

Additional constraints:

- Composite primary key on `(EntryId, DefinitionId)`.
- Amount must be greater than or equal to zero.
- Index supporting historical queries by definition.
- Deleting an entry removes its balances.
- Referenced definitions are protected against accidental cascading deletion.
- Entry and definition ownership must match.

### Calculation strategy

**Do not persist calculated totals.** Calculate them from individual balances:

```text
Total assets      = SUM(asset balances)
Total liabilities = SUM(liability balances)
Net worth         = Total assets - Total liabilities
```

This prevents inconsistencies after editing entries or permanently deleting definitions.

An entry containing only zero balances is valid. An entry containing no balances is **No data**.

## 5. Backend implementation

Follow the existing layered architecture described in [architecture.md](../.github/architecture.md).

### Proposed API endpoints

| Method | Endpoint | Purpose |
|---|---|---|
| POST | `/net-worth-entries` | Create entry |
| GET | `/net-worth-entries` | Paginated history and filtering |
| GET | `/net-worth-entries/{id}` | Entry details |
| PUT | `/net-worth-entries/{id}` | Update entry |
| DELETE | `/net-worth-entries/{id}` | Delete entry |
| GET | `/net-worth-entries/previous?date=...` | Previous balances |
| GET | `/data` | Replace mock dashboard summary |
| POST | `/financial-definitions/{id}/archive` | Archive definition |
| POST | `/financial-definitions/{id}/restore` | Restore definition |
| GET | `/financial-definitions/{id}/deletion-impact` | Calculate deletion consequences |
| DELETE | `/financial-definitions/{id}` | Confirmed permanent deletion |

Extend definition listing to support retrieving archived definitions.

### Example create request

```json
{
  "entryDate": "2026-12-24",
  "values": [
    {
      "definitionId": 1,
      "amount": 15000.00
    },
    {
      "definitionId": 2,
      "amount": 50000.00
    },
    {
      "definitionId": 3,
      "amount": 320000.00
    }
  ]
}
```

The client must not supply the owner, definition kind or calculated totals.

### Backend responsibilities

- **Domain:** Entry models, balance models, business invariants and repository contracts.
- **Application:** Commands, queries, validation, calculations and definition lifecycle.
- **Infrastructure:** EF Core mappings, PostgreSQL migrations, transactions and repository implementations.
- **API:** Authenticated controllers, request and response contracts, OpenAPI documentation and error mapping.

All operations must be scoped to the authenticated user's `user_id` claim, following the existing financial definitions implementation.

Use machine-readable error codes for cases such as:

- `duplicate_entry_date`
- `future_entry_date`
- `invalid_amount`
- `missing_definition_value`
- `duplicate_definition_value`
- `definitions_changed`
- `entry_not_found`
- `entry_modified`
- `deletion_impact_changed`

## 6. Corner cases

### Entry creation and editing

| Scenario | Expected behavior |
|---|---|
| No definitions exist | Prevent creation and provide links to Assets and Liabilities. |
| Only assets exist | Allow entry; liabilities total is zero. |
| Only liabilities exist | Allow entry; net worth may be negative. |
| All balances are zero | Allow entry; display zero totals. |
| A balance is empty | Prevent saving. |
| A balance is negative | Reject it. |
| More than two decimal places | Reject rather than silently round. |
| Future date | Reject on both frontend and backend. |
| Entry already exists for the date | Offer to edit the existing entry. |
| Backdated entry | Use currently active definitions. |
| Definition added after historical entry | Do not modify previous entries. |
| Editing an old entry | Use its original surviving definitions, including archived ones. |
| Editing the date to an occupied date | Reject the change. |
| Definition changed while form is open | Reject stale submission and offer to refresh while preserving compatible input. |
| Double-clicking Save | Prevent duplicate submission and enforce database uniqueness. |
| Two sessions edit the same entry | Detect concurrent modification and prevent silent overwrites. |
| Network failure during save | Preserve entered values and allow retry. |

### Historical consistency

| Scenario | Expected behavior |
|---|---|
| Definition renamed | Display current name throughout history. |
| Definition archived | Preserve historical balances and totals. |
| Definition restored | Resume tracking using the original ID. |
| Definition permanently deleted | Remove only its historical balances and recalculate totals. |
| Last balance removed from an entry | Keep its date as **No data**. |
| User selects a No data date | Offer to refill it using currently active definitions. |
| Latest entry becomes empty | Dashboard falls back to the latest non-empty entry. |
| All entries become empty | Dashboard displays its empty state. |
| Latest entry deleted | Recalculate dashboard using the previous non-empty entry. |
| Asset and liability have the same name | Distinguish them by kind and ID. |
| User attempts to access another user's data | Reject without revealing whether the record exists. |
| Date changes around midnight or daylight saving | Use Europe/Warsaw consistently. |

### Important financial distinction

Suppose a user sells an apartment.

**Archiving** the apartment preserves the fact that they owned it in previous months.

**Permanently deleting** the apartment removes its contribution to every historical net worth calculation.

These are fundamentally different operations, which is why archiving should be the default.

## 7. Implementation roadmap

| Phase | Scope | Priority |
|---|---|---|
| 1 | Database schema, domain models, constraints and migration | Essential |
| 2 | Definition archiving, restoration and safe permanent deletion | Essential |
| 3 | Entry CRUD, validation and previous balance retrieval | Essential |
| 4 | New entry Angular page and live calculations | Essential |
| 5 | History table, details, editing, deletion and filtering | Essential |
| 6 | Replace dashboard mock data with actual calculations | Essential |
| 7 | Integration testing, accessibility, error handling and documentation | Essential |
| 8 | Historical charts and trend analysis | Future |

Testing should accompany each implementation phase, rather than being deferred entirely to phase 7.

## 8. Testing strategy

### Backend unit tests

- Financial calculations, including negative net worth.
- Amount validation and decimal precision.
- Date validation and timezone boundaries.
- Definition completeness.
- Historical entry editing rules.

### Integration tests

Using the existing PostgreSQL Testcontainers infrastructure:

- Entry creation, updating and deletion.
- Duplicate dates and concurrent requests.
- Cross-user data isolation.
- Archive and restore behavior.
- Permanent deletion and transactional consistency.
- Empty historical entries.
- Individual definition history.
- Real dashboard calculations.

Existing mock-data expectations in [DataEndpointTests.cs](../NetWorthTracker.Api/NetWorthTracker.IntegrationTests/NetWorthTracker.IntegrationTests/DataEndpointTests.cs) will need updating.

### Frontend tests

- Dynamic balance fields.
- Copy previous balances.
- Live financial totals without floating-point rounding errors.
- Required field validation.
- Delete and archive confirmation dialogs.
- History filtering and empty states.
- Keyboard navigation, focus management and accessibility.

## 9. Future extensions

The proposed data model supports adding the following without redesigning balance storage:

- Net worth charts over time.
- Individual asset and liability charts.
- Monthly and yearly comparisons.
- Absolute and percentage changes.
- Asset allocation breakdowns.
- Debt-to-asset ratios.
- CSV and Excel exports.

---

**Recommendation:** Implement phases 1–7 as the first release. The key architectural decision is to store individual balances against stable definition IDs rather than storing only aggregated financial totals. This provides the foundation for both historical reporting and future analytics.
