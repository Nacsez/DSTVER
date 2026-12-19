# DSTVER 1.0.0 preparation · 19 December 2026

This record accompanies the proposed first public release. The downloadable builds and
their test results must be tied to the exact Git commit in the release manifest. Keep
raw traces, machine paths, screenshots and exported parts outside the repository.

## Reproduction and desktop observations

Run the Release build with an isolated user configuration. Use synthetic NC1 parts,
including a 480 × 160 × 80 mm channel with five 44 mm web holes and paired flange slots,
a plate and an angle. Use the dark theme at 11 pt and repeat the destination checks
with the light theme. No customer parts are needed for the illustrations.

- Open the channel and select BO line 30. The middle hole highlights. Frame the feature,
  reset the view and select the IK block on line 45 to locate a slot. A PNG export with
  the selection option checked includes the highlighted bore.
- Open F1. Search for `highlight a hole`, open Viewer and Inspector and follow the article
  tree. Check Exporting at the smallest allowed window. A dark caption inherited the
  light palette during the first inspection. The themed caption is now readable.
- Inspect STL and STEP, choose a file and open the receipt. Select all three parts and
  export STEP twice to the same folder. The second batch preserved the first files and
  wrote three distinct names. Confirmations keep operation exceptions visible. Long
  reports and file hashes are selectable under Details. The first implementation
  wrapped the dialog title vertically. The corrected layout uses one short heading.
- Cancel a model export and verify the viewer remains usable. Minimize and restore the
  workspace three times. Before the fix, a zero-sized client left hundreds of pixels
  assigned to the footer. The restored 1664 × 991 client now consistently allocates
  89, 864 and 38 pixels to the ribbon, workspace row and footer.

## Independent checks

FreeCAD 1.0.2 opened nine files from the single and repeated batch checks. Each
STEP was one valid closed solid. Each STL was a single closed component. The channel
had 18,924 faces and the expected 480 × 160 × 80 mm bounds in both formats.
The first offline setup passed install, startup and uninstall on the test PC.
The wizard preview exposed broken line wrapping in its driver guidance. Repeat
the packaging and wizard checks with the revised text before sharing the installer.

## Revalidation

Use SDK 10.0.405 and the repository's locked dependencies. The focused suite passed
114 tests. Run the complete local suite with authorized fixtures, then package from
a clean checkout using the [offline packaging procedure](../RELEASE_PACKAGING.md).

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -VerifyOpenGl
```

On this host, the local sample top/bottom beam hole case took over two minutes
in previous runs. If the runner’s inactivity watchdog interrupts it, preserve
that evidence. Exercise the unchanged runner with `-TestFilter "FixtureSource!=Local"`
and run the complete build separately with a bounded five-minute inactivity limit.

```powershell
dotnet test tests/DSTVER.Tests -c Release --no-build --no-restore --blame-hang --blame-hang-timeout 5m --blame-hang-dump-type mini --logger trx
```

Retain the TRX files, build summaries, installer logs, independent mesh and CAD
read-back, SHA-256 inventory and exact source ID with the build. Host installation
alone cannot establish clean-VM, upgrade or display-driver coverage. Review the
[publication gates](../../RELEASE_POLICY.md) before publishing the draft.
