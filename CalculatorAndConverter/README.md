# Calculator & Unit Converter

A console application in C# / .NET 10: a calculator, a unit converter, and a Ghanaian Cedi (GHS) to
US Dollar (USD) converter with a live exchange rate.

I built it in **Week 1**. In **Week 7 (Assignment 07: Tested Engineering Challenge)** I came back to it,
refactored it so every part could be tested, and extended the tests from 62 to 189. The tests found six
bugs, which are now fixed.

| | Week 1 | Week 7 |
|---|---|---|
| Automated tests | 62 | **189** |
| Line coverage | 37.6 % | **99.2 %** |
| Branch coverage | 51.9 % | **100 %** |
| Console, input and network code tested | No | Yes |
| Build | Warnings allowed | Warnings are errors, .NET analyzers on, CI on every push |

## Contents

1. [Setup and running](#1-setup-and-running)
2. [Features](#2-features)
3. [Refactoring for testability](#3-refactoring-for-testability)
4. [Bugs the new tests found](#4-bugs-the-new-tests-found)
5. [Test coverage: what is and is not tested](#5-test-coverage-what-is-and-is-not-tested)
6. [How the tests are written](#6-how-the-tests-are-written)
7. [Architecture](#7-architecture)
8. [Assumptions](#8-assumptions)
9. [Known limitations](#9-known-limitations)

## 1. Setup and running

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` should print `10.x`).

```bash
git clone https://github.com/luckybaraka/zhuwa-projects.git
cd zhuwa-projects/CalculatorAndConverter

dotnet run --project src/CalculatorAndConverter   # start the app
dotnet test                                       # run all 189 tests, about 1 second, no internet needed
```

To measure coverage yourself:

```bash
dotnet test --collect:"XPlat Code Coverage"
```

This writes a `coverage.cobertura.xml` file under `tests/CalculatorAndConverter.Tests/TestResults/`.

## 2. Features

- **Calculator**: add, subtract, multiply or divide any number of values, left to right; or type a
  whole expression such as `2 * 4 - 3 / 5`, with the usual precedence, parentheses and unary minus.
- **Unit converter**: kilometres and miles, Celsius and Fahrenheit, both ways.
- **Currency converter**: GHS to USD using a live rate from the internet, a built-in rate, or a rate
  you type. If the live rate cannot be fetched, it falls back to the built-in rate.
- **Safe input**: anything invalid is explained and asked for again. Closing the input (Ctrl+Z on
  Windows, Ctrl+D on Linux and macOS) ends the program cleanly.

```text
Choose an option: 1
Choose an operation: 5
Expression: 0.1 + 0.2
= 0.3
Choose an option: 3
Enter amount in GHS: 100
Choose a rate source: 1
Fetching the live rate...
Live rate: 1 GHS = 0.084013 USD
100.00 GHS = 8.40 USD  (rate: 1 GHS = 0.084013 USD)
```

## 3. Refactoring for testability

The Week 1 maths was already in pure `Core` classes and had tests. The rest could not be tested
automatically:

| Problem in Week 1 | Why it blocked testing | Change |
|---|---|---|
| `ConsoleApp` and `InputReader` called the static `Console` directly | A test cannot type into or read from the real console | Both take a `TextReader` and `TextWriter`. The app gets `Console.In` and `Console.Out`; tests use `StringReader` and `StringWriter` |
| `LiveFxRateService` created its own static `HttpClient` | Every test would call the real internet: slow, flaky and impossible to make fail on purpose | The `HttpClient` is passed in. Tests give it a fake `HttpMessageHandler` that returns any response or error |
| `ConsoleApp` created `new LiveFxRateService()` itself | The menu could not be tested without the network | `ConsoleApp` depends on an `IExchangeRateSource` interface, and tests pass a fake |
| The rate was fetched with `.GetAwaiter().GetResult()` | Blocking on async code; no timeout or cancellation to test | `GetUsdPerGhsAsync(CancellationToken)`, awaited all the way up to `Program` |
| `catch (Exception)` around the fetch | Any bug looked like "no internet", and tests could not tell the difference | Failures become one `ExchangeRateUnavailableException`, and only that is caught |
| Number parsing was inside the input loops | Rules could only be tested through the console | `NumberParser` in `Core`: pure functions, tested directly |
| Static classes for the console layer | No instances to set up per test | Instances built from their dependencies |

[`Program.cs`](src/CalculatorAndConverter/Program.cs) is now the only place that touches the real
console and network. I kept it to three lines so leaving it untested is a small risk.

I didn't use a mocking library or a dependency injection container. Hand-written fakes in
[`Fakes.cs`](tests/CalculatorAndConverter.Tests/App/Fakes.cs) are short and readable, and `Program`
only creates three objects.

## 4. Bugs the new tests found

| Bug | Example | Fix |
|---|---|---|
| Numbers depended on the PC's language settings | On a German or French PC, `1.5` was read as **15** | `NumberParser` always uses `.` as the decimal point. `,` is refused, because `1,5` is ambiguous |
| `NaN` and `Infinity` were accepted as numbers | Typing `NaN` printed `Result: NaN` | Only finite numbers are accepted |
| Results too large for a `double` printed as infinity | `1e308 * 10` printed `Result: ∞` | `Calculator` and `ExpressionEvaluator` report "The result is too large to calculate." |
| A live rate of 0 or less crashed the app | `{"rates":{"USD":0}}` passed parsing, then the conversion threw an unhandled exception | `ExchangeRateParser` refuses it, and the app falls back to the built-in rate |
| Bad JSON threw several different exception types | Invalid JSON threw `JsonException`; a text rate threw `InvalidOperationException`. The old test only asserted "any exception" | Every unusable response throws `FormatException` |
| Floating-point noise was shown | `0.1 + 0.2` printed `0.30000000000000004` | Results are shown rounded to 10 decimal places |

**Do the tests really catch these?** To check, I put each fix back to the old code, one at a time,
and ran the suite. Every change made tests fail:

| Fix reverted | Failing tests |
|---|---|
| Overflow check removed | 6 |
| Machine culture used for numbers | 4 |
| `NaN` and `Infinity` accepted | 5 |
| Rate of zero accepted | 3 |
| `catch (Exception)` restored | 1 |
| Display rounding removed | 2 |
| Closed input no longer ends the session | 23 |

## 5. Test coverage: what is and is not tested

**Tested:** 189 tests, 99.2 % of lines and 100 % of branches.

| Class | Tests | What they check |
|---|---|---|
| `Calculator` | 28 | Each operation with two and many numbers, signs, divide by zero, overflow, empty and null lists |
| `ExpressionEvaluator` | 38 | Precedence, left-to-right order, unary signs, parentheses, divide by zero, overflow, and the exact message for 13 kinds of invalid input |
| `NumberParser` | 32 | Valid formats, refused formats (commas, `NaN`, `Infinity`, `1e999`, text), and the same result under German, French and US culture |
| `ExchangeRateParser` | 15 | The real response shape, and 12 unusable responses, each ending in `FormatException` |
| `DistanceConverter`, `TemperatureConverter`, `CurrencyConverter` | 29 | Known values (freezing, boiling, -40, absolute zero), negative input, round trips, exact `decimal` money, invalid amount and rate |
| `InputReader` | 11 | Every re-prompt loop, whitespace, and closed input |
| `LiveFxRateService` | 11 | Success, the URL requested, HTTP 404, 429 and 500, no connection, timeout, unusable bodies, cancellation by the caller |
| `ConsoleApp` | 25 | Whole sessions through every menu path, error messages, all three rate sources, fallback after a failed fetch, unexpected errors not being hidden, and a non-English machine |

**Not tested automatically, and why:**

- **`Program.cs`** (3 lines, the only 0.8 % of lines not covered). It connects the real console and
  network, so a test would need the real internet. I checked it by running the app, including a live
  rate fetch.
- **The real exchange rate API.** Tests use a fake handler, so they stay fast and reliable and can
  produce errors on purpose. If open.er-api.com changed its response format, the tests would not
  notice, but the app would fall back to the built-in rate instead of crashing.
- **What happens at the real keyboard**, such as how a particular terminal handles Ctrl+Z. Tests
  give closed input through `StringReader`, which reaches the same code.
- **Exact floating-point output for every input.** Tests check known values to a stated precision,
  not every possible double.
- One line counted as uncovered in `CurrencyConverter` is the declaration of a `decimal` constant,
  which the coverage tool reports separately. The constant itself is used by several tests.

Coverage shows which code ran, not whether it was checked. That is why I also did the revert check
in [section 4](#4-bugs-the-new-tests-found), which shows the tests fail when behaviour breaks.

## 6. How the tests are written

- **xUnit**, in one project: [`tests/CalculatorAndConverter.Tests`](tests/CalculatorAndConverter.Tests),
  with `Core/` and `App/` folders that match the source.
- **Names follow `Method_Scenario_ExpectedResult`**, so a failure explains itself, for example
  `Divide_ZeroAmongManyNumbers_ThrowsDivideByZeroException` or
  `Currency_LiveRateUnavailable_FallsBackToBuiltInRate`. I renamed Week 1 tests that did not say
  enough, such as `Zero_ConvertsToZero` and `ParseRate_InvalidJson_Throws`.
- **Arrange, act, assert**, with one behaviour per test. `[Theory]` covers many inputs to one rule.
- **Error tests check the message**, not only the exception type, because the message is what the
  user sees.
- **No real network, no waiting**. The timeout test uses a 50 ms client timeout, and the whole
  suite runs in about a second.
- **Console sessions are scripted.** `Session("1", "5", "0.1 + 0.2")` types those lines and returns
  everything written to the screen. When the lines run out, input closes, which also tests the
  clean exit.
- I ran the suite 5 times in a row with no failures, and it runs again in
  [GitHub Actions](../.github/workflows/calculator-and-converter.yml) on Linux for every push.

## 7. Architecture

```text
Program.cs            builds everything: Console.In/Out, one HttpClient, LiveFxRateService
   │
   ▼
App/   (input and output)
   ConsoleApp ──uses──▶ InputReader            (TextReader / TextWriter)
        │
        └──uses──▶ IExchangeRateSource ◀──implements── LiveFxRateService (HttpClient)
   │
   ▼
Core/  (pure logic: no console, no network)
   Calculator, ExpressionEvaluator, NumberParser,
   DistanceConverter, TemperatureConverter, CurrencyConverter, ExchangeRateParser
```

- **Core never does input or output.** Values go in, values or exceptions come out, so it can be
  tested directly.
- **App receives everything it uses.** Nothing in `App` creates a console or a network connection,
  so tests can give it fakes.
- **`double` for maths and measurements, `decimal` for money**, because `decimal` stores values like
  0.10 exactly.
- **Errors are exceptions in Core and messages in App.** For example, `DivideByZeroException` is
  thrown by `Calculator` and shown as "Cannot divide by zero." by `ConsoleApp`.

## 8. Assumptions

- The rate is **how many USD one GHS is worth**. The built-in rate is **1 GHS = 0.0859 USD**
  (mid-market, 6 November 2026, from [Wise](https://wise.com/us/currency-converter/ghs-to-usd-rate)).
  The live rate comes from [open.er-api.com](https://www.exchangerate-api.com/docs/free), which
  needs no API key.
- `.` is the decimal point everywhere, on every machine. This changed in Week 7; before, it depended
  on system settings.
- Amounts and rates must be greater than zero. Measurements and calculator numbers can be negative.
- Conversions are shown to 4 decimal places, money to 2, and calculator results to up to 10. The
  calculations keep full precision.

## 9. Known limitations

- The built-in rate is a fixed snapshot and goes out of date.
- The live rate needs the internet. The app waits up to 10 seconds, then uses the built-in rate.
- Only GHS to USD, and only the unit pairs listed.
- The expression evaluator supports `+ - * /`, parentheses and unary signs, but not powers, roots or
  implicit multiplication such as `2(3)`.
- Thousands separators are refused: type `1000`, not `1,000`.
- With more time I would add a test that calls the real API on a schedule rather than on every
  push, to catch changes to its response format. I would also try mutation testing (for example
  Stryker.NET) to automate the revert check in section 4.
