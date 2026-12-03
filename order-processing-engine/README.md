# Order Processing Engine

Assignment 04 (Week 4): a command-line order processor in C# / .NET 10.

It reads orders from a **JSON file**, **validates** them, **prices** them with a set of
pluggable **pricing rules**, builds **LINQ reports** (top customers, sales per day, top
products, sales by tier, promo usage, per-order totals) and **saves the report to a file**
as text or JSON. Bad or missing data never crashes the run. Each bad order is rejected
with every reason listed, and the rest of the file is still processed.

| | |
|---|---|
| **Tests** | 226 automated tests (195 core + 31 console), all passing |
| **Coverage** | Core: 97.6 % lines, 95.3 % branches. Console app: 99.2 % lines, 99.0 % branches |
| **Build** | Warnings are errors; .NET analyzers (`Recommended`) and code style enforced at build time |
| **CI** | GitHub Actions builds, tests and generates the sample reports on every push touching this folder |
| **Hand-in files** | [`samples/orders.json`](samples/orders.json) (input), [`samples/report.txt`](samples/report.txt) and [`samples/report.json`](samples/report.json) (generated reports) |

---

## Contents

1. [Quick start](#1-quick-start)
2. [Requirements traceability](#2-requirements-traceability)
3. [Input format](#3-input-format)
4. [Pricing rules](#4-pricing-rules)
5. [Handling bad or missing data](#5-handling-bad-or-missing-data)
6. [Reports (LINQ)](#6-reports-linq)
7. [Architecture](#7-architecture)
8. [Engineering decisions](#8-engineering-decisions)
9. [Testing](#9-testing)
10. [Sample run](#10-sample-run)
11. [Assumptions](#11-assumptions)
12. [Known limitations and next steps](#12-known-limitations-and-next-steps)
13. [Project structure](#13-project-structure)

---

## 1. Quick start

**Prerequisite:** [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` should print `10.x`).

```bash
cd order-processing-engine

# Process the sample file and save a text report
dotnet run --project src/OrderProcessing.ConsoleApp -- samples/orders.json --out samples/report.txt

# Same input, JSON report (the format follows the file extension)
dotnet run --project src/OrderProcessing.ConsoleApp -- samples/orders.json --out samples/report.json

# Build and run all tests
dotnet test OrderProcessing.slnx
```

No environment variables, database or network access are needed.

**Options**

| Option | Meaning | Default |
|---|---|---|
| `<input.json>` | The orders file (required) | |
| `-o`, `--out <path>` | Where to save the report. `.json` saves JSON, anything else saves text. Folders are created if needed. | `order-report.txt` |
| `-f`, `--format text\|json` | Force a format regardless of extension | from extension |
| `-t`, `--top <n>` | How many customers / products the "top" sections show (1–100) | 5 |
| `--strict` | Exit with code 4 if any record was rejected (the report is still saved) | off |
| `-h`, `--help` | Show usage | |

**Exit codes:** `0` ok · `1` bad arguments · `2` input file missing / unreadable / not JSON ·
`3` report could not be saved · `4` records rejected (only with `--strict`). These let a
script or CI pipeline tell what went wrong without reading the text.

---

## 2. Requirements traceability

| Requirement | How it is met | Main code | Tests |
|---|---|---|---|
| **Read orders from a JSON file** | System.Text.Json. Accepts a top-level array or `{ "orders": [...] }`. Each order is deserialized on its own so one bad record cannot sink the file. | `OrderFileReader`, `OrderDto` | `OrderFileReaderTests` |
| **Calculate totals** | Per order: gross → line discounts → order discounts → shipping → VAT → total, each step recorded as an `Adjustment`. All money is `decimal`, rounded to cents at each step. | `PricingEngine`, `PriceCalculation`, `PricedOrder` | `PricingEngineTests` |
| **Apply different pricing rules** | Five rules behind one `IPricingRule` interface: bulk quantity, customer tier, promo codes (3 kinds), shipping, VAT. See [section 4](#4-pricing-rules). | `Pricing/Rules/*`, `PricingPolicy` | `PricingRuleTests` |
| **Handle bad or missing data safely** | File-level problems throw a specific `OrderFileException`. Record-level problems become `RejectedOrder` values listing every issue. Fixable gaps become warnings with a safe default. See [section 5](#5-handling-bad-or-missing-data). | `OrderValidator`, `OrderFileReader`, `Issue`, `IssueCodes` | `OrderValidatorTests`, `OrderFileReaderTests` |
| **LINQ reports (top customers, sales per day, ...)** | Seven small, pure LINQ queries: summary, top customers, sales per day, top products, sales by tier, promo usage, order totals. | `SalesQueries`, `SalesReportBuilder` | `SalesQueriesTests` |
| **Save the report to a file** | Text (aligned tables) or JSON. Written to a temp file and then moved into place, so a failure never leaves half a report. | `TextReportFormatter`, `JsonReportFormatter`, `ReportFileWriter` | `ReportOutputTests`, `OrdersAppTests` |
| **Sample input JSON and generated report** | [`samples/orders.json`](samples/orders.json): 29 records over one week, including 11 deliberately broken ones and 5 that trigger warnings. Reports in `samples/`. | | `SampleFileTests` pins every headline figure |

---

## 3. Input format

```json
{
  "orders": [
    {
      "orderId": "ORD-1001",
      "orderDate": "2026-11-23T09:12:00+03:00",
      "currency": "KES",
      "customer": { "id": "C-001", "name": "Amina Otieno", "tier": "Gold" },
      "promoCode": "SAVE10",
      "items": [
        { "sku": "MN-300", "name": "27-inch monitor", "quantity": 2, "unitPrice": 28000.00 }
      ]
    }
  ]
}
```

| Field | Required | Notes |
|---|---|---|
| `orderId` | yes | Must be unique in the file (case-insensitive). |
| `orderDate` | yes | ISO 8601 only: `2026-11-24`, `2026-11-24T14:05:00+03:00`, `...Z`. No offset means UTC. |
| `currency` | no | Missing means KES. Anything else is rejected. |
| `customer.id` | yes | Customers are grouped by this id in reports. |
| `customer.name` | no | Missing: the id is shown instead (warning). |
| `customer.tier` | no | `Standard`, `Silver`, `Gold` (any case). Missing: Standard. Unknown: Standard + warning. |
| `promoCode` | no | Matched ignoring case. Unknown codes are ignored with a warning. |
| `items[].sku` | yes | |
| `items[].name` | no | Missing: the SKU is shown instead (warning). |
| `items[].quantity` | yes | Whole number from 1 to 10,000. |
| `items[].unitPrice` | yes | KES, **excluding VAT**, ≥ 0 (0 allows free items). |

To be forgiving about how files are produced, property names are case-insensitive, numbers
may be written as strings (`"4500.00"`), `//` and `/* */` comments and trailing commas are
allowed, and unknown properties are ignored.

---

## 4. Pricing rules

Rules run in a **fixed stage order**, whatever order they are registered in:

```
line discounts ──► order discounts ──► shipping ──► VAT
 (bulk)             (tier, then promo)  (flat fee)   (16 %)
```

| Stage | Rule | What it does |
|---|---|---|
| Line discount | **Bulk quantity** | 10 % off any **single line** with 10 or more units. |
| Order discount | **Customer tier** | Silver 5 %, Gold 10 % off the subtotal after line discounts. Standard 0 %. |
| Order discount | **Promo code** | `SAVE10`: 10 % off. `FLAT500`: KES 500 off orders of at least KES 5,000. `FREESHIP`: no shipping fee. Unknown or ineligible codes: ignored with a warning. |
| Shipping | **Flat fee** | KES 350, free when the discounted subtotal is KES 10,000 or more (or with `FREESHIP`). |
| Tax | **VAT** | 16 % of (discounted subtotal + shipping). |

All numbers live in one place, [`PricingPolicy`](src/OrderProcessing.Core/Pricing/PricingPolicy.cs).

**Worked example** (order ORD-1018 in the sample: Gold customer, code `SAVE10`, 10 keyboards at KES 4,500):

| Step | Amount (KES) |
|---|---:|
| Gross: 10 × 4,500 | 45,000.00 |
| Bulk 10 % (10 units) | −4,500.00 → 40,500.00 |
| Gold 10 % | −4,050.00 → 36,450.00 |
| SAVE10 10 % | −3,645.00 → 32,805.00 |
| Shipping (≥ 10,000, so free) | 0.00 |
| VAT 16 % on 32,805.00 | +5,248.80 |
| **Total** | **38,053.80** |

This exact example is a unit test (`PricingEngineTests.DefaultRules_WorkedExample`) and
appears in the sample report.

**Money rules, enforced in one class** ([`PriceCalculation`](src/OrderProcessing.Core/Pricing/PriceCalculation.cs)):
amounts are `decimal`; each new amount is rounded to cents (half away from zero); a discount
can never take a line or an order below zero; each kind of change is only allowed in its
own stage (a rule that tries to add a discount during the tax stage throws). Because every
part is rounded before it is added, **the total is always exactly the sum of the printed parts**.

---

## 5. Handling bad or missing data

Problems are handled at the level where they happen.

| Level | Example | What happens | Why |
|---|---|---|---|
| **Whole file** | File missing, no permission, empty, not JSON, wrong shape | `OrderFileException` (with the original exception as `InnerException`). The app prints one clear line and exits with code 2. Nothing is saved. | Nothing useful can be produced, so this is truly exceptional. |
| **One record unreadable** | `"quantity": "three"`, a `null` entry, a number instead of an object | That record becomes a `RejectedOrder` (`RECORD_MALFORMED` / `RECORD_EMPTY`) with the JSON path of the bad field. The rest of the file is processed. | One typo should not lose a whole day's orders. |
| **Order invalid (error)** | No id, bad or future date, no customer id, no items, quantity 0 / 2.5 / 50,000, negative price, USD, duplicate id | The **whole order** is rejected and left out of every total. **All** problems in the record are listed together. | A partly-billed order would make the totals quietly wrong. Listing every issue lets the data be fixed in one pass. |
| **Order fixable (warning)** | No customer name, unknown tier, no product name, unknown promo code, promo minimum not met | The order is processed with a **safe default** and the warning is listed in the report. | Defaults never favour the customer by mistake (an unknown tier gets no discount). |
| **Programming error** | A rule breaking its stage, a domain constructor receiving invalid data | Throws (`InvalidOperationException`, `ArgumentException`) and is **not** caught. | Bugs should fail loudly in tests, not be hidden as "bad data". |

Every rejected record and warning carries a stable **code** (e.g. `ORDER_DATE_INVALID`,
see [`IssueCodes`](src/OrderProcessing.Core/Common/IssueCodes.cs)) plus a readable message,
so tests check codes rather than wording. The report has a section for each, and the
invariant *records read = orders processed + records rejected* is tested on the sample file.

The app only catches the two "whole job failed" exceptions (`OrderFileException`,
`ReportWriteException`). There is no `catch (Exception)`.

---

## 6. Reports (LINQ)

All queries are in [`SalesQueries`](src/OrderProcessing.Core/Reporting/SalesQueries.cs). Each
is a small pure function over priced orders, tested on its own.

| Section | Query | Notes |
|---|---|---|
| Summary | `Summarize` | Records, processed, rejected, customers, units, gross, discounts, net, shipping, VAT, revenue, average order, date range |
| Top customers | `TopCustomers` | `GroupBy` customer id → `Sum` total paid → `OrderByDescending` → `Take(n)`. Name and tier come from the customer's latest order (`MaxBy`). |
| Sales per day | `SalesPerDay` | Written in **query syntax** (`group ... by ... into ... orderby ... select`). Uses the date in the order's own time zone. |
| Top products | `TopProducts` | `SelectMany` over lines → `GroupBy` SKU → net sales, units, distinct orders |
| Sales by tier | `SalesByTier` | Customers, orders, net sales and discounts per tier |
| Promo codes | `PromoCodes` | Times applied, times ignored, discount given |
| Order totals | `OrderTotals` | One row per order, so every figure can be checked by hand |

```csharp
// Top customers: group, aggregate, rank.
orders
    .GroupBy(o => o.Order.Customer.Id, StringComparer.OrdinalIgnoreCase)
    .Select(group => new { ..., Spent = group.Sum(o => o.Total) })
    .OrderByDescending(c => c.Spent)
    .ThenBy(c => c.Id, StringComparer.Ordinal)      // stable tie-break → deterministic output
    .Take(count)
    .Select((c, index) => new CustomerSales(index + 1, ...));
```

**Terms used in the report:** *gross* = quantity × unit price. *Net sales* = gross minus
all discounts, excluding shipping and VAT. *Revenue / total paid* = net sales + shipping + VAT.

---

## 7. Architecture

### Layers

```
┌───────────────────────────────────────────────────────────────────────────┐
│ OrderProcessing.ConsoleApp   (exe: orders)                                │
│   Program ─► OrdersApp ─► CliParser                                       │
│   Parses arguments, runs the pipeline, maps exceptions to exit codes,     │
│   prints a short summary. No business logic.                              │
└──────────────────────────────────┬────────────────────────────────────────┘
                                   │ uses
┌──────────────────────────────────▼────────────────────────────────────────┐
│ OrderProcessing.Core   (class library, no console I/O)                    │
│                                                                           │
│  Input           Validation        Pricing             Reporting          │
│  ─────           ──────────        ───────             ─────────          │
│  OrderFileReader OrderValidator    PricingEngine       SalesQueries (LINQ)│
│  OrderDto        ValidatedOrder    IPricingRule ◄─ 5   SalesReportBuilder │
│  RejectedOrder   ValidationOutcome PriceCalculation    Output/            │
│  OrderFile-                        PricedOrder           Text/Json        │
│   Exception                        PricingPolicy         formatters,      │
│                                                          ReportFileWriter │
│  Domain: Order, OrderLine, Customer, CustomerTier                         │
│  Common: Issue, IssueCodes, Money, Guard                                  │
│  Processing: OrderProcessor (read → validate → price)                     │
└───────────────────────────────────────────────────────────────────────────┘
```

### The pipeline

```mermaid
flowchart LR
    F[orders.json] --> R[OrderFileReader]
    R -->|OrderRecord| V[OrderValidator]
    R -->|unreadable| X[RejectedOrder]
    V -->|ValidatedOrder| P[PricingEngine]
    V -->|invalid| X
    P -->|PricedOrder| Q[SalesQueries]
    X --> Q
    Q --> S[SalesReport]
    S --> T[Text / JSON formatter]
    T --> W[ReportFileWriter] --> O[report.txt / report.json]
```

Each arrow is a different type. Raw JSON (`OrderDto`, every field nullable) cannot reach
pricing; only a validated `Order` can. So the compiler makes sure validation happens before pricing.

### Responsibilities

| Type | One job |
|---|---|
| `OrderFileReader` | Turn a file into raw records. Decide which records are unreadable. |
| `OrderValidator` | Turn raw records into clean `Order`s, or reject them with all reasons. |
| `Order`, `OrderLine`, `Customer` | Hold valid data; constructors refuse invalid values (defence in depth). |
| `IPricingRule` (×5) | One pricing policy each. |
| `PriceCalculation` | Enforce the money rules (rounding, no negatives, stage order). |
| `PricingEngine` | Run the rules in stage order. |
| `OrderProcessor` | Connect read → validate → price; gather rejects and warnings. |
| `SalesQueries` | LINQ aggregations. |
| `IReportFormatter` (×2) | Turn a report into text. No I/O. |
| `ReportFileWriter` | Save text to disk safely. |
| `OrdersApp`, `CliParser` | Command line only. |

---

## 8. Engineering decisions

### D1. Pricing rules are small classes behind one interface, run by stage
Each rule implements `IPricingRule { Name; Stage; Apply(PriceCalculation) }`. Adding a rule
(say, a weekend discount) means writing one class and adding it to `PricingPolicy`. No other
code changes. *Alternative:* one big `CalculateTotal` method with `if`s, which is shorter
today but every new rule makes it harder to test and easier to break.
*Why stages:* discount order changes the result (10 % then KES 500 ≠ KES 500 then 10 %), so
the order is explicit (`PricingStage`) rather than depending on registration order.

### D2. Discounts compound, in a documented order
Tier discount is applied before the promo code, and a percentage promo applies to the
already-discounted subtotal. *Alternative:* add percentages together (Gold 10 % + SAVE10 10 %
= 20 %). Compounding is what most tills do, and it is the less generous option.

### D3. The money rules live in `PriceCalculation`, not in each rule
Rules ask the calculation to `DiscountLine`, `DiscountOrder`, `ChargeShipping`, `AddTax`.
The calculation rounds, clamps at zero, records an `Adjustment` and checks the stage. A
new rule cannot forget to round or accidentally make a total negative.

### D4. `decimal`, rounded at every step
`double` cannot represent 0.10 exactly. Rounding each adjustment to cents (half away from
zero, like a receipt) means printed parts always add up to the printed total. This is tested
(`Total_IsAlwaysTheSumOfItsParts`, `Summarize_PartsAddUpToRevenue`).

### D5. Exceptions for the whole file, values for single records
Following the .NET guidance on exceptions: a missing or corrupt file is exceptional, so it
throws a **specific** exception type (`OrderFileException`, keeping the original as
`InnerException`), caught in exactly one place. A bad order inside a good file is
*expected*, so it is a `RejectedOrder` value. Using exceptions for that would mean
try/catch per record and would lose the "all reasons at once" behaviour.

### D6. Each order is deserialized on its own
The file is parsed once into a `JsonDocument`; then each element is deserialized
separately. If the whole array were deserialized in one call, a single `"quantity": "three"`
would throw and lose every order. This found a real bug during testing: the per-order
deserializer needed the same comment/trailing-comma settings as the document parser,
otherwise an order containing a comment was rejected. There is now a test for it.

### D7. DTOs are separate from domain types
`OrderDto` mirrors the untrusted JSON (everything nullable, quantity read as `decimal` so
`2.5` gives a clear "must be a whole number" message instead of a type error). `Order` is
the trusted version. Validation is the only bridge.

### D8. Reject the whole order, not just the bad line
If one line of an order is bad, billing the rest would under-charge the customer and still
show a "valid" total. Rejecting the order and listing why is safer. The report shows it,
and `--strict` turns it into a non-zero exit code for automated pipelines.

### D9. Duplicate ids: the first *valid* order wins
A rejected order does not "claim" its id, so a broken record followed by a corrected copy
still counts the corrected copy. Ids are compared ignoring case.

### D10. Time is injected (`TimeProvider`)
The "future date" check and the report timestamp read a `TimeProvider`, so tests use a
`FakeTimeProvider` and are repeatable. Nothing calls `DateTime.Now`.

### D11. Queries are pure functions; formatters do no I/O
`SalesQueries` takes orders and returns rows. Formatters take a report and return a string.
Only `ReportFileWriter` touches disk. Each part is tested without files, and adding a CSV
format would be one new `IReportFormatter`.

### D12. Safe file writing
The report is written to `<path>.tmp` and then moved over the target. If writing fails
part-way (disk full, permissions), the previous report is untouched and the temp file is
cleaned up.

### D13. Deterministic output
Every sort has a tie-break on a stable key (id, SKU, date) and all formatting uses the
invariant culture, so the same input always gives the same report on any machine.

---

## 9. Testing

```bash
dotnet test OrderProcessing.slnx
# with coverage
dotnet test OrderProcessing.slnx --collect:"XPlat Code Coverage"
```

| Project | Tests | Focus |
|---|---:|---|
| `OrderProcessing.Core.Tests` | 195 | Domain invariants, JSON reading (shapes, leniency, malformed records, missing files), every validation error and warning, each pricing rule alone, the engine (stage order, guards, worked example, sums), each LINQ query including empty input and tie-breaks, text/JSON output, safe file writing, and an end-to-end check of the sample file |
| `OrderProcessing.ConsoleApp.Tests` | 31 | Argument parsing (every option, every error), and the whole app run against temporary files: success, `--strict`, missing file, invalid JSON, unwritable report path, help |

**Approach**

- Pricing rules are tested **one at a time** in an engine containing only that rule, then
  together through the default policy. Query tests use an engine with **no rules**, so expected
  numbers are easy to read.
- Validation tests assert on **issue codes**, not message text.
- `SampleFileTests` pins every headline number of the committed sample (records, revenue,
  VAT, top customer, ...), so the handed-in report cannot drift from the code.
- Tests that touch the disk use unique temp folders and clean up after themselves.

**Not covered:** `Program.cs` (three lines of wiring), and the `IOException` branch of
`OrderFileReader.ReadFile` for a file locked by another process, which is hard to set up
the same way on every OS.

---

## 10. Sample run

```text
$ dotnet run --project src/OrderProcessing.ConsoleApp -- samples/orders.json --out samples/report.txt
Read 29 records from orders.json: 18 processed, 11 rejected, 5 warnings.
Revenue KES 273,023.40 from 9 customers, 2026-11-23 to 2026-11-29.
Top customer: Amina Otieno (C-001), KES 109,498.20.
  Rejected record #8: The order has no orderId.
  Rejected ORD-1008: '2026-11-31T10:00:00+03:00' is not a valid date. Use ISO 8601, e.g. 2026-11-24 or 2026-11-24T14:05:00+03:00.
  Rejected ORD-1011: Item 1 (KB-100): quantity must be at least 1 (was 0). (+1 more)
  Rejected ORD-1014: The order could not be read: 'items[0].quantity' has the wrong type or format.
  Rejected ORD-1016: Currency 'USD' is not supported; all amounts must be in KES.
  Rejected ORD-1013: Order id 'ORD-1013' was already used by an earlier order in the file.
  Rejected record #21: The record is null.
  Rejected ORD-1019: The order has no customer.
  Rejected ORD-1021: Item 1 (HS-700): quantity must be a whole number (was 2.5).
  Rejected ORD-1023: The order date 2027-01-15T10:00:00+03:00 is in the future.
  Rejected ORD-1024: The order has no items.
Report saved to .../order-processing-engine/samples/report.txt
```

An extract of [`samples/report.txt`](samples/report.txt):

```text
2. TOP 5 CUSTOMERS (by total paid, KES)
---------------------------------------
  #  Customer  Name             Tier      Orders  Units  Total paid  Avg order
  -  --------  ---------------  --------  ------  -----  ----------  ---------
  1  C-001     Amina Otieno     Gold           3     17  109,498.20  36,499.40
  2  C-004     David Ochieng    Gold           3      8   54,288.00  18,096.00
  3  C-005     Fatuma Hassan    Silver         2      5   41,598.76  20,799.38
  4  C-006     Kevin Mutua      Standard       1     52   18,583.20  18,583.20
  5  C-003     Wanjiru Njoroge  Standard       3     13   17,632.00   5,877.33

3. SALES PER DAY (KES)
----------------------
  Date        Day  Orders  Units  Net sales    Revenue
  ----------  ---  ------  -----  ---------  ---------
  2026-11-23  Mon       3      7  58,756.50  68,969.54
  2026-11-24  Tue       4     58  38,805.00  45,825.80
  2026-11-25  Wed       3     10  14,520.00  18,061.20
  2026-11-26  Thu       2      6  32,722.50  38,364.10
  2026-11-27  Fri       2     16  44,355.00  51,451.80
  2026-11-28  Sat       2      7  30,576.00  35,874.16
  2026-11-29  Sun       2     10  12,480.00  14,476.80
```

The full report also has the summary, top products, sales by tier, promo codes, a table of
every order's totals, every rejected record with all its reasons, and every warning.

---

## 11. Assumptions

- One currency, **KES**. Orders in any other currency are rejected rather than converted.
- Unit prices in the input **exclude VAT**. VAT is 16 % and is also charged on shipping.
- An order counts towards the calendar day **in its own time zone** (an order at 23:30
  Nairobi time on the 29th is a sale on the 29th).
- A date without a time-zone offset is UTC. Only ISO 8601 dates are accepted, so
  `03/04/2026` can never be read as the wrong month.
- Orders dated more than one day after "now" are mistakes and are rejected (one day of
  slack allows for time zones).
- More than 10,000 units on one line is treated as a data-entry error.
- A customer is identified by id only. If their name or tier differs between orders, the
  most recent order's values are shown.
- Product sales are reported **after line discounts but before order-level discounts**,
  because a tier or promo discount belongs to the whole order, not to any product.
- Pricing rules and promo codes are fixed in code (`PricingPolicy`). That is enough for
  an assignment, but a real shop would load them from configuration.

---

## 12. Known limitations and next steps

| Limitation | Impact | What I would do with more time |
|---|---|---|
| The whole file is loaded into memory | Fine for thousands of orders; not for gigabytes | Stream with `Utf8JsonReader` / `JsonSerializer.DeserializeAsyncEnumerable` and aggregate as orders arrive |
| Pricing configuration is in code | Changing a discount needs a rebuild | Load rules and promo codes from a JSON config file validated at start-up |
| Promo codes have no expiry date or usage limit | `SAVE10` works forever | Add `ValidFrom` / `ValidTo` and per-customer limits to `Promotion` |
| Order-level discounts are not spread across products | Product revenue is slightly higher than what was really collected for that product | Allocate order discounts to lines pro rata (with a rounding remainder rule) |
| One promo code per order | | Allow a list, with a rule for which codes can combine |
| No product catalogue | A SKU's name comes from the order, so typos create "different" names for the same SKU | Validate SKUs and names against a catalogue file |
| One report per run | JSON and text need two runs | Allow `--out` more than once |
| Synchronous file I/O | Fine for a CLI | Async I/O if this became a service |

---

## 13. Project structure

```
order-processing-engine/
├── OrderProcessing.slnx
├── Directory.Build.props          # shared strict build settings (warnings = errors, analyzers)
├── .editorconfig                  # code style, enforced at build time
├── samples/
│   ├── orders.json                # sample input (good, bad and borderline orders)
│   ├── report.txt                 # generated text report
│   └── report.json                # generated JSON report
├── src/
│   ├── OrderProcessing.Core/
│   │   ├── Common/                # Issue, IssueCodes, Money, Guard
│   │   ├── Domain/                # Order, OrderLine, Customer, CustomerTier
│   │   ├── Input/                 # OrderFileReader, OrderDto, RejectedOrder, OrderFileException
│   │   ├── Validation/            # OrderValidator, ValidatedOrder, ValidationOutcome
│   │   ├── Pricing/               # PricingEngine, PriceCalculation, PricedOrder, PricingPolicy, Promotion
│   │   │   └── Rules/             # Bulk, CustomerTier, PromoCode, Shipping, Vat
│   │   ├── Processing/            # OrderProcessor, ProcessingResult, OrderWarning
│   │   └── Reporting/             # SalesQueries (LINQ), SalesReportBuilder, report rows
│   │       └── Output/            # Text/Json formatters, ReportFileWriter, ReportWriteException
│   └── OrderProcessing.ConsoleApp/ # Program, OrdersApp, CliParser, ExitCodes
└── tests/
    ├── OrderProcessing.Core.Tests/
    └── OrderProcessing.ConsoleApp.Tests/
```

CI: [`.github/workflows/order-processing-engine.yml`](../.github/workflows/order-processing-engine.yml)
