# Agent instructions

<!-- vibe-workspace:common:start -->
## Shared engineering rules

- Use English for source, documentation and Git history. Reply in the owner's preferred language. Keep changes focused and preserve unrelated work.
- Keep `main` and `dev` as the permanent branches. Use a temporary branch for changes to `dev` and squash it after review. Promote `dev` to `main` through a pull request that preserves ancestry. Remove temporary branches after verifying integration. Preserve work already on either permanent branch.
- Require a pull request for `main` where GitHub supports it. Use zero required reviewer approvals and retain the owner's administrator bypass. Protect `main` and `dev` from force pushes and deletion. Respect required checks and unresolved conversations. Obtain explicit owner authorization for Git delivery.
- Start or rerun remote CI/CD only when the owner explicitly requests that run. Use `workflow_dispatch` as the only entry event. Reusable workflows may run as part of an explicitly dispatched workflow. Pushes, pull requests, tags, releases, schedules, and ordinary project scripts must never launch CI/CD.
- Use the smallest requested build scope. Select the project, platform, architecture, and configuration where applicable. Use Debug for local development by default. All-target builds, release publication, and Store packaging require an explicit request.
- Run builds and tests only with explicit owner authorization, and report what was actually verified. Safe local policy and syntax inspection may verify configuration changes without building or running workflows.
- Keep artifact retention scoped to the relevant channel and target. Preserve the previous successful set until the replacement is complete. Keep package provenance and checksums where applicable. Published release assets require separate authorization to remove.
- Keep private business notes, credentials, machine paths, logs and generated output out of Git. Keep temporary output in the project's ignored artifacts directory and remove task-owned intermediates when done.
- Keep open work in `.github/tasks/todo.md`, reusable lessons in `lessons.md`, durable technical decisions in `memory.md`, and the latest completed activity in `done.md`. Keep records concise and link to their source instead of duplicating it.
- Use one public launcher under `scripts/` for the interactive menu and direct commands. Preserve existing automation and keep support files internal.
- Use the solution root's ignored `artifacts/` for all generated builds, packages, logs and intermediates. Scope temporary files to `artifacts/tmp/` and clean each run's scratch data on success and failure. Keep project scratch out of AppData, home directories and system temp.
- Prefer the newest compatible shared tools and package caches. Use WiX 5 for Windows installers. Recreate missing inputs after cleanup from trusted sources, validating downloads and keeping build-only copies under `artifacts/`.
- Keep only the latest successful development set per product, platform, architecture and required channel. Stage replacements separately and retain the previous set until success. Preserve published assets and unrelated files.
<!-- vibe-workspace:common:end -->

## Scope and orientation

This is Umberto Giacobbi's VibeWare brand repository. It holds the manifesto,
brand artwork, press kit, asset provenance, source-header template and the shared
licensing library in `src/VibeWare.Licensing`. Use
`scripts/VibeWare.ps1 -Command licensing` to build and sign its managed DLL
and generate the corresponding MSBuild reference. The
portable Photo Organizer is maintained in a separate workspace; an Ai-Toolbox
handover does not authorize importing that application here.

Read `README.md`, `PROJECT-CONTEXT.md` and the documents relevant to the
requested change before editing. For artwork, press assets, distribution and
reuse, also read `PRESS-KIT.md` and `LICENSE`.

Speak with the owner in Italian. Write repository documentation in English
unless the owner requests another language.

## Working practice

- Inspect Git status first and preserve existing tracked and untracked work.
- Make focused changes within the user's request. Do not manufacture feature
  requests, migrate another project or process media archives from a handover.
- Keep private inventories, source-media descriptions, logs, credentials and
  application runtime data out of this public repository.
- Do not install dependencies, rebuild media or start the external application
  merely to initialize or edit documentation.
- Validate Markdown links and review the final diff for documentation changes.
  Regenerate assets only when the requested work requires it, and inspect the
  resulting media before claiming the change is complete.
- Report current checks separately from historical reports and unresolved
  runtime, installation, hardware or publishing checks.
- When adding or modifying functions, put one separate comment line above the
  function for each parameter and each applicable exception; explain non-obvious
  behavior inside the function.
- Use the shared Git delivery rules above for documentation and code.

## Brand and asset constraints

- Preserve the spelling **VibeWare**, creator **Umberto Giacobbi**, and primary
  tagline: `Human intent. AI implementation. Accountable human review.`.
- The approved source is `Branding/vibeware-logo.png`. Preserve its original
  pixels, colors, dimensions and transparent canvas. Derivatives must remain
  identifiable as derivatives.
- Follow 1980s computing, lo-fi and pixel art, without neon effects. Archived
  alternatives and wordmark candidates do not replace the approved floppy.
- Preserve the transparent floppy animation's centered insertion, foreground
  placement over the lower white bezel and progressive masking inside the dark
  slot. Its rebuild script is `tools/Build-FloppyAnimation.ps1`.
- Keep third-party motion references local unless redistribution rights are
  established. Do not describe raster assets as SVG or vector masters.
- Do not imply universal AI usage, human review, endorsement or verified quality.

## Windows releases using VibeWare Licensing

- Deliver a portable ZIP or an MSI for a Windows release that uses the shared trial. Include the signed `VibeWare.Licensing.dll` and the relevant license notices. Coordinate the DLL version with VibeWare.
- Sign the DLL, application executables and MSI with the Certum certificate `Open Source Developer Umberto Giacobbi` via SimplySign Desktop and use the Certum timestamp service. Verify the signatures before distribution.
- Start the 21-day trial on first use, per Windows user and product. Give the MSI and portable ZIP the same product ID so they share the trial. After expiry, show a notice on startup with a **Continue** action and keep all features available.

## Publication and related software

The canonical manifesto URL is
`https://umbertogiacobbi.biz/vibeware/manifesto`, supplied by the owner. Use it
in documentation and source-header templates. Accept this address as given;
do not check its availability unless the owner requests verification.
The source-header template does not establish that it was applied to or
reviewed in any named project.

The repository's MIT materials do not establish redistribution rights for the
separate application's icons, fonts, models or other dependencies. Check the
application's own license and attribution before packaging it.

For Photo Organizer work, read its own README, applicable agent instructions
and the owner's dated handover in that workspace. Preserve the current
no-build/no-restart boundary until the owner requests work that changes it.
Original cleanup requires the application's exact persisted preview,
verification and confirmation workflow; never substitute permanent deletion.

## Local media tooling

- When explicitly requested, use `tools/Build-FloppyAnimation.ps1` to rebuild the approved animation with local FFmpeg. It does not invoke GitHub Actions.

## Local build layout

Run `pwsh -NoProfile -File ./scripts/VibeWare.ps1` from this checkout for the menu. Use direct commands for automation.
