# Build and verify Meadow 9.6

The standard SDK project includes the Meadow UI. The package builder creates a new Windows x64 apphost, WPF application, libraries, launcher and fieldbook from this source tree. Both map images and the native save reader dependency come from the checked-in inputs. No earlier App folder or local game is required.

Start in the directory containing PalCalc.sln. Install .NET SDK 10.0.405 and Python 3.11 or newer. A first build needs NuGet restore. Use the exact SDK in global.json. The included runtime and native library hashes belong to that SDK and snapshot.

For a Windows build with WPF tests, the offline diagnostic shell, and a launch of the freshly unpacked final ZIP, run this PowerShell line.

~~~powershell
python .\Meadow.Portable\package.py --windows-checks
~~~

For a cross-build on Linux, run the following command. It compiles the UI test project and records the Windows-only checks as pending.

~~~sh
python3 Meadow.Portable/package.py
~~~

The default output folder is output. Pass --out with a new directory for a second run. Build.ps1 is an optional Windows wrapper. The working tree is copied into an isolated directory using Meadow.Portable/SourceFiles.txt. Add new required inputs to the list when adding files. It excludes user saves, personal settings, prior releases, intermediate and generated directories. The build intentionally stops if a listed source file is missing or if a binary lacks attribution. Update Components.csv and the license notices when changing dependencies.

## What runs

1. Rebuild the original model and solver tests. Reject skipped or failed cases.
2. Publish Release_NoBundle for win-x64. Keep the apphost's internal target PalCalc.UI.dll and name the executable Meadow.exe. Compile the outer .NET Framework 4.8 launcher separately.
3. Recreate the local fieldbook and check every inner record. Include both offline maps, native decompression library and notices. Verify independent binary hashes against the recorded upstream inputs.
4. Run Meadow.Audit against the packaged fieldbook. The --stability mode exercises shared application code and selected methods in the published DLLs. It uses a disposable profile and synthetic GVAS header. The standard run recalculates worker, combat and passive exports.
5. On Windows, run the UI tests, launch an isolated MEADOW_QA build and check the actual release ZIP through the outer launcher. The latter validates opening the world picker, data pack, maps and species. A manual smoke command from an isolated extracted release is shown below.

~~~powershell
(Start-Process -FilePath '.\Meadow.exe' -ArgumentList '--smoke' -Wait -PassThru).ExitCode
~~~

Zero indicates success. The package contains a source snapshot, a component inventory, test summaries and SHA256SUMS.txt. The sibling output files include a separate copy of Source.zip and the release checksum. Report timings and provenance vary between runs.

## GitHub

The Windows workflow runs on a manual request, main pushes, matching tags and pull requests. It records the source commit in the build report, tests the actual archive and uploads the outputs as a workflow artifact. Compare the package digest printed on the run page to the downloaded ZIP. The workflow uses pinned action revisions. See the [AI authorship disclosure and upstream attribution](../README.md). It has read-only repository permissions and does not create releases or change visibility. Review all third-party terms before redistribution.

## Further testing

Use copied saves with two different owners. Test player selection, imports of partial and complete player files, refresh during searches, and a worker returning from an expedition. Compare both owners' plans, inventory counts and source file hashes. Use an actual mine and workshop to check the 4-star Alpha extension, and compare normal and Alpha HP under matched conditions. The included data uses the v29 snapshot and Palworld 1.1 comparison tables.
