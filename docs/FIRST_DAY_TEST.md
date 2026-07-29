# First Day at Work — Test Plan

This is the exact sequence for validating Reynolds VIN Phone Lookup against the real Reynolds
application for the first time. Nothing here has been tested against real Reynolds yet — that
validation happens as you follow these steps. Go in order and stop at the first step that
doesn't behave as expected.

Keep this rule the whole time: **the app is read-only toward Reynolds.** It never writes
anything back into a Reynolds customer record — only VIN search values go into Reynolds, and
everything else flows out to Excel.

## Before you start

- Build the app on the work machine (see `README.md` → "Building on Windows"), or copy over an
  already-built `publish/` folder.
- Have a small test spreadsheet ready: an .xlsx file with a `VIN` header and a handful of real
  VINs you can look up and visually double-check against Reynolds yourself.
- Tesseract's English language data (`eng.traineddata`) needs to be in a `tessdata` folder next
  to the app's .exe. See README for where to get it — OCR will fail to start without it. (If UI
  Automation ends up covering the phone field for your Reynolds install, you may not need OCR at
  all — that's exactly what step 6 below finds out.)

## Steps

**STEP 1 — Open Reynolds and log in.**
Do this manually, as you always do. The app never touches your credentials, MFA, or login screen.

**STEP 2 — Open the VIN lookup screen.**
Navigate Reynolds to wherever a VIN can be typed and searched. Leave it there.

**STEP 3 — Launch Reynolds VIN Phone Lookup.**
Run the .exe (or `dotnet run` if launching from source during testing).

**STEP 4 — Select your Excel spreadsheet.**
Click **SELECT EXCEL FILE** and choose your test spreadsheet.

**STEP 5 — Run Calibration.**
Click **CALIBRATE REYNOLDS**. This opens the 6-page wizard:
1. Confirms the spreadsheet.
2. Asks you to make sure Reynolds is navigated to the VIN screen (you already did this in Step 2).
3. **Identify VIN entry field** — click "Start 5-second capture," then hover your mouse over
   Reynolds's VIN input box (don't click it) until the countdown reaches zero.
4. **Identify customer phone area** — click "Draw region," then drag a rectangle over the area
   of the Reynolds screen where customer name/address/phone normally appears.
5. Configure the **return-to-search action** — if Reynolds needs a keypress or a click to get
   back to a searchable VIN field after showing a customer, set that up here. If the VIN field
   just stays available, leave "No action needed" selected.
6. **Run a test VIN** — enter an Excel row number and click "Run Test VIN."

**STEP 6 — Verify Reynolds shows the correct record.**
Watch what actually happens on screen during the step-6 test: does the VIN get typed correctly,
does Enter get pressed once, and does Reynolds show the customer you expect?

While you're here, use **Inspect Reynolds UI** (on the main dashboard) to hover over the phone
field and see whether Windows UI Automation can read it directly. If it can, results will be
more reliable and faster than OCR; if not, OCR will be doing the work and reading quality will
depend on how you drew the region in step 5.4 above — tighter around just the label/value pairs
usually reads better than a huge region.

**STEP 7 — Verify the phone written to Excel matches Reynolds.**
Open the spreadsheet (or check the wizard's result text) and confirm the `Phone` and
`Lookup Status` columns for that row match what Reynolds actually displayed. If Reynolds showed
no phone, confirm the row is marked `NO PHONE`, not blank-with-no-explanation.

**STEP 8 — Test 5 VINs.**
Close the wizard, go back to the main dashboard, and use **TEST CURRENT VIN** (with different
row numbers) or a 5-row test spreadsheet with **START**, to run 5 VINs. Review every row.

**STEP 9 — Review.**
Confirm: phones match, "no phone" rows are correct, invalid VINs (if any) were skipped safely,
and the app returned to a searchable VIN field between every VIN without you touching the
keyboard or mouse.

**STEP 10 — Test 20 VINs, then review again.**
Same as step 8, larger batch. Try a **PAUSE** and **RESUME** partway through, and confirm the
spreadsheet already has the phones written for rows completed before you paused.

**STEP 11 — Only then, run the full spreadsheet.**
Use **START** on the real batch. Periodically glance at the dashboard (processed / found /
no-phone / errors) and the Excel file — it's saved after every row, so you can check progress
live. If anything looks wrong, click **STOP** — Reynolds is left alone (never closed), and the
spreadsheet reflects everything completed so far. Resuming later (relaunch, **START** again)
picks up from the first incomplete row automatically.

## If something doesn't work

- **Wrong window gets typed into**: the app checks the Reynolds window is in the foreground
  before every keystroke and refuses to type if it isn't (rows come back `LOOKUP ERROR` instead
  of typing into the wrong place). If this keeps happening, re-run calibration step 3 and 5 —
  the window title substring captured there may be matching more than one window, or the
  Reynolds window title changed.
- **Every row comes back OCR UNCERTAIN**: the calibrated region in step 5.4 is probably too
  loose, too tight, or the font/zoom in Reynolds is small. Re-draw the region tighter around the
  actual label/value text, or zoom Reynolds in if possible, and re-test.
- **Every row comes back NO PHONE even when Reynolds shows one**: check the region again, and
  check whether the label Reynolds uses is one of: `PH`, `Phone`, `Phone Number`, `Home Phone`,
  `Cell`/`Cell Phone`, `Mobile`/`Mobile Phone`, `Work Phone`. If Reynolds uses some other wording
  entirely, that's useful to know — the label-matching rules are centralized in one place
  (`PhoneLabelMatcher` in the Core project) and can be extended.
- **LOOKUP ERROR on every row**: likely the wait strategy/timeout from calibration doesn't match
  how Reynolds actually loads a result. Try the "PhoneLabelAppears" wait strategy (the default)
  first; if Reynolds's result screen takes longer than 15 seconds to render, increase the
  timeout in the calibration file.

## What "done" looks like tonight vs. what's still unverified

Everything in this document is the **real-Reynolds validation** the project explicitly could not
skip by testing at home. Automated/mock-Reynolds testing (see `README.md`) proves the Excel
logic, VIN validation, phone parsing, and state machine are correct in isolation — it does not
and cannot prove Reynolds itself behaves the way this app assumes. Treat every result on this
page as the first real evidence either way.
