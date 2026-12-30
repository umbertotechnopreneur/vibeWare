# VibeWare licensing

This small .NET library tracks 21 days from first use for each direct Windows
product and user. An MSI and a portable ZIP use the same product ID and record.
The library returns the trial status so the app can show a notice and keep its
features available. Microsoft Store licensing stays in the app's Store integration.

- Trial records live in `%LOCALAPPDATA%\VibeWare\Licensing\Trials`. Windows DPAPI
  protects each record for the current user and product. A marker in the lock
  file distinguishes a missing initialized record from first use.
- Diagnostic logs live in `%LOCALAPPDATA%\VibeWare\Licensing\Logs`, with one
  current log and at most one rotated copy per product. Entries include UTC
  timestamps, event names and error codes.
- Build on Windows with `pwsh -NoProfile -File ./scripts/VibeWare.ps1 -Command licensing`.
  Copy the DLL and the generated `.props` from `artifacts/licensing/` together.
  The launcher requires the owner's Certum signing certificate in
  `CurrentUser\My` and verifies the signature and timestamp.

A missing or unverifiable initialized record can trigger a notice without
blocking the app. Local state remains under the Windows user's control.
