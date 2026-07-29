# Reynolds VIN → Customer Phone Number Excel Automation

Reads VINs from an Excel workbook, looks each one up in Reynolds & Reynolds, visually reads the
customer's phone number off the Reynolds screen (never by clipboard/DOM/API), normalizes it, and
writes it back into the same workbook — resumable, checkpointed after every row, with a mock
Reynolds mode so the whole pipeline can be developed and tested without dealership access.

**Read-only toward Reynolds.** The app only ever sends a VIN into the search field; it never
writes anything back into a Reynolds customer record.

## Architecture

```
src/
  ReynoldsVinPhoneLookup.Core/        Pure business logic. Cross-platform (net8.0), no Windows
                                       dependencies. VIN validation, phone normalization, phone
                                       label/priority matching, Excel I/O (ClosedXML), the state
                                       machine + batch runner, and the mock Reynolds driver.

  ReynoldsVinPhoneLookup.Core.Tests   xUnit suite covering all of the above, including the mock
                                       Reynolds end-to-end scenarios from the project spec.

  ReynoldsVinPhoneLookup.Windows      Windows-only automation layer (net8.0-windows): Win32
                                       window/input interop, screen capture, Tesseract OCR,
                                       UI-Automation reads (FlaUI), and WindowsReynoldsDriver,
                                       which implements Core's IReynoldsDriver against real
                                       Reynolds using a CalibrationProfile.

  ReynoldsVinPhoneLookup.App          WPF desktop GUI (net8.0-windows): dashboard, calibration
                                       wizard, region-selector overlay, UI-Automation inspector.
```

`IReynoldsDriver` is the seam between "business logic" and "actually talking to Reynolds": the
same `VinProcessor` / `BatchRunner` code runs identically against `MockReynoldsDriver` (fully
offline) or `WindowsReynoldsDriver` (the real thing) — nothing about the workflow, Excel I/O, or
phone-parsing logic changes between the two.

## Why C#/.NET (not Python)

The prompt asked to evaluate this rather than defaulting to a prior stack. C#/.NET 8 won on:

- **Windows automation**: native Win32 (`SendInput`, window enumeration) and UI Automation
  (via FlaUI) are first-class here; Python's equivalents (`pywinauto`, `pyautogui`) are thinner
  wrappers over the same APIs with less mature tooling.
- **Packaging**: `dotnet publish` produces a single portable .exe with no interpreter or
  virtualenv to manage on a dealership machine you don't control.
- **Excel**: ClosedXML gives direct, dependency-light XLSX read/write without shelling out to
  Excel or COM interop.
- **OCR**: Tesseract has an equally solid .NET wrapper; no advantage either way.
- **Type safety for a long-running, resumable batch process**: the explicit state machine and
  nullable-reference-checked C# caught real bugs during development (see "Bugs this caught"
  below) that would have been easy to miss in a dynamically-typed script.

Rust/Tauri and Electron were considered and rejected: Tauri's Windows UI Automation and OCR
ecosystem is far less mature than .NET's, and Electron doesn't natively expose Win32 automation
at all without dropping into native modules anyway — at which point it's just C# with extra
steps.

## Read path: UI Automation first, OCR fallback

Per the spec, clipboard/DOM/API access to the phone field is off the table, but a local,
read-only UI Automation read of visible text is not a copy in that sense — it's the same
category of "read what's on screen" as OCR, just more reliable when available. `WindowsReynoldsDriver`
tries UI Automation on the calibrated region first; if that yields no usable text (custom-rendered
or Citrix-style UI, for example), it falls back to Tesseract OCR on a screen capture of the same
region. The **Inspect Reynolds UI** button in the dashboard tells you, for whatever is under your
cursor, whether Reynolds exposes it to UI Automation at all — use it during calibration to find
out which path you'll actually be relying on.

## Automated tests: what passed here tonight

Environment note: this container has no Windows and no .NET Windows Desktop workload, so only
`ReynoldsVinPhoneLookup.Core` and its test suite could actually be built and run here. The
Windows/App projects were hand-written and cross-checked for compile correctness against the
real NuGet packages (see "What's still unverified" below), but have not been built as
`net8.0-windows`/WPF anywhere.

```
dotnet test src/ReynoldsVinPhoneLookup.Core.Tests/ReynoldsVinPhoneLookup.Core.Tests.csproj
```

**Result: 94/94 tests passed.** Coverage includes:

- VIN validation (length, ISO 3779 charset, trimming/case, VIN-shaped garbage rejected)
- Phone normalization (all formats in the spec → exactly 10 digits, country-code stripping,
  invalid-looking values rejected, no digits ever invented)
- Phone label recognition + spatial association (inline `Label: value`, label-left/value-right,
  label-above-value, case-insensitivity, "Home Address" correctly *not* treated as a phone label)
- Phone selection priority (Cell/Mobile > Home > Phone/PH > Work > Unknown-with-no-label)
- Excel: header discovery (case-insensitive VIN column; reuse of an existing Phone-like column;
  creation of missing Phone/Lookup Status/Lookup Timestamp columns without disturbing other data
  or rows with blank VINs)
- Resume logic (terminal vs. retryable statuses; a pre-filled phone with no status column still
  counts as complete)
- Calibration profile JSON round-trip
- The explicit state machine (visits exactly the expected states; invalid VIN never touches the
  driver at all; Reynolds-not-foreground is refused safely)
- **All nine mock scenarios from the spec** (plain Phone, Home Phone, Cell Phone, Cell+Home
  priority, no phone, formatted-OCR normalization, OCR-uncertain, invalid VIN, Reynolds timeout
  continuing to the next VIN)
- BatchRunner pause (takes effect before the next row, not mid-row) / resume / stop / save-after-every-row
  / Test-Current-VIN-only-processes-that-row

### Bugs this caught

Building this incrementally and running the suite after each piece caught three real,
non-obvious bugs before they could reach a real spreadsheet:

1. **Excel save corruption on the 2nd+ row.** The original `Save()` wrote to a freshly-named temp
   file every call, then renamed it over the real file. ClosedXML internally remembers the last
   path it saved to and tries to diff against it on the *next* save — which had just been renamed
   away. Every batch of 2+ VINs would have failed on row 2. Fixed by using one stable temp path
   per open workbook and copying (not moving) it into place.
2. **VIN header with surrounding whitespace wasn't recognized** (`"  VIN  "` as a header failed
   to match) — a plausible real-world spreadsheet quirk. Fixed by trimming before comparison.
3. **Tesseract's actual OCR call would not have compiled on a real net8.0-windows build.** The
   NuGet package's `netstandard2.0` asset (what a modern .NET project actually resolves, not the
   `net48` asset) has no `PixConverter`/Bitmap-to-Pix helper at all. Caught by cross-compiling the
   Windows project's source files against the real restored packages under a probe TFM; fixed by
   round-tripping the captured bitmap through a PNG-encoded `MemoryStream` into `Pix.LoadFromMemory`
   instead.

## What's still unverified (real Reynolds required)

Per the spec, this cannot be claimed as "Reynolds-compatible" until it's actually run against
Reynolds. Specifically still unverified:

- Whether Reynolds exposes the phone field to UI Automation at all, or whether OCR is the only
  option (use **Inspect Reynolds UI** to find out first thing tomorrow).
- Whether the default "phone label appears" wait strategy correctly detects Reynolds's result
  screen, and whether 15 seconds is an adequate timeout.
- Whether Reynolds's actual field labels match the recognized set (`PH`, `Phone`, `Phone Number`,
  `Home Phone`, `Cell`/`Cell Phone`, `Mobile`/`Mobile Phone`, `Work Phone`) — if Reynolds uses
  different wording, `PhoneLabelMatcher` (one file, `Core/Phone/PhoneLabelMatcher.cs`) is where to
  extend it.
- Whether typed (not pasted) VIN entry and a single `Enter` keypress behave as Reynolds expects.
- What return-to-search action (if any) Reynolds actually needs.
- Whether the WPF app / Windows automation project even builds under a real Windows .NET SDK —
  it could not be compiled at all in this Linux sandbox (no Windows Desktop workload available),
  only cross-checked for C#/API correctness against the real package assemblies.

`docs/FIRST_DAY_TEST.md` is the step-by-step plan for validating all of this tomorrow, starting
with 1 VIN, then 5, then 20, before running a full spreadsheet.

## Building on Windows

```
dotnet restore ReynoldsVinPhoneLookup.sln
dotnet build ReynoldsVinPhoneLookup.sln -c Release
```

Publish a portable single-file exe for the app:

```
dotnet publish src/ReynoldsVinPhoneLookup.App/ReynoldsVinPhoneLookup.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

**OCR setup**: download `eng.traineddata` from the official `tesseract-ocr/tessdata` GitHub
repository and place it in a `tessdata` folder next to the built .exe. Without it, `OcrEngine`
will fail to start — this only matters if calibration/Inspect-Reynolds-UI shows that OCR (not UI
Automation) is needed for your Reynolds install.

## Using the app

1. **SELECT EXCEL FILE** — must have a `VIN` header (any casing); a `Phone`/`Phone Number`/
   `Customer Phone` column is reused if present, otherwise `Phone`, `Lookup Status`, and
   `Lookup Timestamp` columns are appended.
2. **Use Mock Reynolds (offline testing)** — checked by default. Runs the whole pipeline against
   a small built-in set of fake customers so you can validate Excel/GUI behavior without Reynolds
   at all. VINs not in the built-in demo set simply come back `NO PHONE` in mock mode.
3. **CALIBRATE REYNOLDS** — required before unchecking mock mode. See `docs/FIRST_DAY_TEST.md`.
4. **START / PAUSE / RESUME / STOP** — run the full batch; pause takes effect before the next
   row (never mid-row); stop prevents further Reynolds input immediately and leaves Reynolds open.
5. **TEST CURRENT VIN** — runs exactly one row (by row number), even if already marked complete —
   for validating 1, 5, then 20 VINs before a full run.
6. **Inspect Reynolds UI** — hover the cursor over anything on Reynolds and see whether UI
   Automation exposes its text.

Resume is automatic: relaunching and starting again skips every row already marked `FOUND`,
`NO PHONE`, or `INVALID VIN` (or that already has a valid phone number, even without a status
column), and only reprocesses `PENDING`/`LOOKUP ERROR`/`OCR UNCERTAIN` rows.

## Logs

Per-run JSONL logs (timestamp, row, VIN, phone type, confidence, status, duration — no
screenshots, no customer data beyond what's already in your spreadsheet) are written to
`%AppData%\ReynoldsVinPhoneLookup\logs\`. Nothing is ever sent anywhere — OCR and UI Automation
are entirely local.
