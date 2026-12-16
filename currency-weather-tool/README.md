# Currency and Weather Tool

Assignment 05 (Week 5): a console tool in C# / .NET 10 that converts money and shows the
current weather, using free public APIs that need no key.

```text
$ cwt brief 2500 KES EUR New York
Fetching... (Ctrl+C to cancel)
2,500.00 KES = 17.86 EUR
  Rate     1 KES = 0.007143 EUR
  Updated  2026-12-16 00:02 UTC
  Source   Rates By Exchange Rate API (https://www.exchangerate-api.com)
New York, United States: Drizzle, 11.0 °C
  Feels like  10.4 °C
  Humidity    94 %
  Wind        4.1 km/h
  Local time  2026-12-16 00:45
  Source      Weather data by Open-Meteo.com (https://open-meteo.com)
```

## Contents

1. [Setup and usage](#1-setup-and-usage)
2. [Where each requirement is met](#2-where-each-requirement-is-met)
3. [When async is useful, and when it is not](#3-when-async-is-useful-and-when-it-is-not)
4. [Handling network failures](#4-handling-network-failures)
5. [Cancellation](#5-cancellation)
6. [Design](#6-design)
7. [Testing](#7-testing)
8. [Assumptions and known limitations](#8-assumptions-and-known-limitations)

## 1. Setup and usage

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and an internet connection.

```bash
cd currency-weather-tool
dotnet build
dotnet test

dotnet run --project src/CurrencyWeather.ConsoleApp -- convert 100 USD KES
dotnet run --project src/CurrencyWeather.ConsoleApp -- weather Nairobi
dotnet run --project src/CurrencyWeather.ConsoleApp -- weather Paris --country US
dotnet run --project src/CurrencyWeather.ConsoleApp -- brief 100 USD KES Nairobi
```

| Option | Meaning | Default |
|---|---|---|
| `--country <code>` | Two-letter country, for city names that exist in several places | best match |
| `--timeout <seconds>` | Time allowed per attempt, 1 to 120 | 10 |
| `--retries <count>` | Extra attempts after a temporary failure, 0 to 5 | 2 |
| `--help` | Show help | |

| Exit code | Meaning |
|---|---|
| 0 | Success |
| 2 | Wrong usage |
| 3 | Network or service failure |
| 4 | Unknown city or currency |
| 130 | Cancelled with Ctrl+C |

Results go to standard output. Progress and errors go to standard error, so
`... convert 100 USD KES > result.txt` saves only the result.

## 2. Where each requirement is met

| Requirement | Where |
|---|---|
| `HttpClient` with `async` and `await` | [`ApiClient.cs`](src/CurrencyWeather.Core/Http/ApiClient.cs), called by [`CurrencyService.cs`](src/CurrencyWeather.Core/Currency/CurrencyService.cs) and [`WeatherService.cs`](src/CurrencyWeather.Core/Weather/WeatherService.cs) |
| Handle network failures | [`ApiClient.cs`](src/CurrencyWeather.Core/Http/ApiClient.cs), explained in [section 4](#4-handling-network-failures) |
| Support cancellation | [`Program.cs`](src/CurrencyWeather.ConsoleApp/Program.cs) turns Ctrl+C into a token that reaches every request and delay, explained in [section 5](#5-cancellation) |
| Explain where async is useful and unnecessary | [Section 3](#3-when-async-is-useful-and-when-it-is-not) |

## 3. When async is useful, and when it is not

**Async is about waiting, not about speed.** `await` gives the thread back while something
outside the program (a server, a disk, a timer) does its work. One request does not finish
any sooner because it was awaited. If there is nothing to wait for, async adds cost and
complexity and gives nothing back.

### Where it is useful in this tool

- **HTTP requests.** Almost all of the time is spent waiting for a server. No thread is blocked
  during that wait.
- **Running independent requests together.** `brief` starts both lookups and then awaits
  `Task.WhenAll`. The total is the slower lookup, not the sum. Typical times from three runs of
  each command on one connection, including about the same program start-up each time:

  | Command | Time |
  |---|---|
  | `convert` | 2.1 s |
  | `weather` | 2.9 s |
  | `brief` (both) | 2.9 s |

- **Cancelling.** An asynchronous request accepts a `CancellationToken`, so Ctrl+C takes effect
  in the middle of a wait.
- **Waiting before a retry.** `Task.Delay` can be cancelled and holds no thread. `Thread.Sleep`
  does neither.

### Where it is unnecessary in this tool

- **Parsing arguments, calculating `amount * rate`, formatting text.** This is processor work that
  finishes in microseconds. These are ordinary methods.
- **Parsing the JSON.** The response is already in memory as bytes when parsing starts, so `Parse`
  uses the synchronous `JsonSerializer.Deserialize`. `DeserializeAsync` is worth it when reading a
  large body directly from the network or a file.
- **Writing a few lines to the console.** Nothing else needs the thread at that moment.
- **The two weather requests.** They are awaited, but they cannot run *together*: the forecast
  needs the coordinates that the city search returns. Async does not remove a real dependency.

### In general

| Situation | Use async? | Why |
|---|---|---|
| Web server handling many requests that wait on a database or API | Yes, the strongest case | Threads serve other users during the waits, so the same server handles more load |
| Desktop or mobile app calling a service | Yes | The interface stays responsive |
| Several independent I/O operations | Yes, with `Task.WhenAll` | The waits overlap |
| Console tool making one request | Small benefit | Nobody else needs the thread. Cancellation and timeouts are the real gain |
| Heavy calculation | Not by itself | There is no waiting. Use `Task.Run` to keep an interface responsive, or `Parallel` to use more cores |
| Short in-memory work | No | The state machine costs more than it saves |

Mistakes avoided here: blocking with `.Result` or `.Wait()` (wastes the thread and can deadlock in
apps with a UI thread), `async void` (its exceptions cannot be caught by the caller), wrapping
synchronous code in `Task.Run` just to make it look asynchronous, and accepting a token without
passing it on.

## 4. Handling network failures

`ApiClient` turns every failure into one exception type, `ApiException`, with a kind and a message
written for the user.

| What happens | Result | Retried? |
|---|---|---|
| No internet, DNS failure, connection refused or dropped, TLS error | `Network` | Yes |
| No answer within the timeout, or HTTP 408 | `Timeout` | Yes |
| HTTP 5xx | `ServerError` | Yes |
| HTTP 429 | `RateLimited` | Yes, unless the service asks for a wait over 10 s |
| Other unsuccessful status | `Rejected` | No, the same request would fail again |
| Not JSON, or fields missing (a Wi-Fi sign-in page, a changed API) | `InvalidResponse` | No |
| Unknown city or currency | `NotFound` | No |

- Retries wait 0.5 s, then 1 s, doubling each time. A `Retry-After` header replaces that wait.
- Retrying is safe because every request is a GET, which changes nothing on the server.
- In `brief`, if one lookup fails, the other result is still printed and the exit code is 3 or 4.
- ExchangeRate-API reports an unknown currency as **HTTP 200** with an error in the body, so checking
  the status code alone is not enough.

To see it without disconnecting, send the traffic to a proxy that does not exist (Bash):

```text
$ HTTPS_PROXY=http://127.0.0.1:9 dotnet run --project src/CurrencyWeather.ConsoleApp -- convert 1 USD KES --retries 1
Fetching... (Ctrl+C to cancel)
Could not connect to ExchangeRate-API. Check your internet connection. Retry 1 of 1 in 0.5 s...
Error: Could not connect to ExchangeRate-API. Check your internet connection.
```

## 5. Cancellation

1. The first Ctrl+C cancels a `CancellationTokenSource` instead of killing the process.
2. Its token is passed through every method to `HttpClient` and to the delay between retries.
3. The tool prints `Cancelled.` and exits with code 130. A second Ctrl+C ends the process at once.

A timeout and a cancellation look the same to `HttpClient`: both throw
`OperationCanceledException`. `ApiClient` checks whether the *user's* token was cancelled. If it was,
the exception passes through and nothing is retried. If not, it was the timeout, which is a failure
and can be retried.

## 6. Design

```mermaid
flowchart LR
    P[Program<br/>Ctrl+C, HttpClient] --> T[ToolApp<br/>runs a command, exit codes]
    T --> C[CommandParser]
    T --> F[Formatter]
    T --> CS[CurrencyService]
    T --> WS[WeatherService]
    CS --> A[ApiClient<br/>timeout, retry, errors]
    WS --> A
    A --> E1[open.er-api.com]
    A --> E2[Open-Meteo<br/>city search, forecast]
```

`CurrencyWeather.Core` holds the lookups and never touches the console. `CurrencyWeather.ConsoleApp`
holds everything the user types and sees.

| Decision | Reason |
|---|---|
| ExchangeRate-API for rates | Tested against Frankfurter, whose v1 API left the Kenyan shilling out of its answer without an error |
| One `HttpClient` for the whole run | Reuses connections. Creating one per request can exhaust sockets |
| Timeout per attempt, with `HttpClient.Timeout` switched off | `HttpClient.Timeout` covers one call and cannot be told apart by token or driven by a test clock. A linked token does both |
| Retry written by hand | About 15 lines, and the assignment is about understanding this. In a larger product I would use `Microsoft.Extensions.Http.Resilience` |
| No interfaces for the services | Each has one implementation. Tests replace the network below `HttpClient`, so more of the real code is tested |
| No dependency injection container | `Program` creates two objects |
| `decimal` for money | `double` cannot store values such as 0.10 exactly |
| Missing weather fields are errors | Otherwise a missing temperature would be shown as 0 °C |

## 7. Testing

`dotnet test` runs 83 tests without using the internet. Line coverage is 92 % for Core and 90 % for
the console app. `Program.cs` is not covered by the automated tests; I checked it by running the tool.

- `HttpClient` is real. Only its message handler is replaced, so requests, status codes and bodies
  take the real path.
- A fake clock moves timeouts and retry delays forward, so a 10-second timeout is tested without
  waiting 10 seconds.
- Two tests use local sockets to check the real handler: a refused connection, and cancelling a
  server that never answers.
- One test proves `brief` runs its lookups together: each fake server waits for the other request to
  arrive, so a one-after-the-other version would never finish.
- Checked by hand on Windows: all commands against the live APIs, and a real Ctrl+C during a request,
  which ended the tool in under 0.1 s with exit code 130.

Warnings are errors, and [GitHub Actions](../.github/workflows/currency-weather-tool.yml) builds and
tests every push that touches this folder.

## 8. Assumptions and known limitations

**Assumptions**

- Daily rates are accurate enough. They are for information, not for trading.
- The best match is the city the user means. The full place name is printed so a wrong match is visible.
- A dot is the decimal separator. `1,5` is refused because it could mean 1.5 or 15.

**Limitations**

- Nothing is cached, so every run needs the network.
- Retry delays have no random part. That matters when many clients retry at once, not for one person.
- Results use two decimals even for currencies without them, such as the yen. Amounts below 1 show more.
- Units are metric only, and the tool shows current weather, not a forecast.
- Both APIs are free services with usage limits and no guarantee of availability.
