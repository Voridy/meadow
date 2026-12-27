# Meadow 9.6

Meadow is a Windows x64 companion for Palworld based on **[PalCalc by Tyler Camp and contributors](https://github.com/tylercamp/palcalc)**. It brings breeding plans, your save’s roster, base staffing, upgrades and combat comparisons into one desktop app.

**AI authorship** — OpenAI’s ChatGPT and Codex wrote **all Meadow-specific code and changes**. No human wrote or edited that code by hand. Voridy directed the work through prompts, tested early builds and reported problems. AI also wrote Meadow’s documentation, tests and build workflow. This disclosure covers Meadow’s additions. Tyler Camp and the other PalCalc contributors deserve credit for the original application, and third-party work belongs to its respective authors.

[Changes in 9.6](Notices/Changes-9.6.txt) · [Windows builds](https://github.com/Voridy/meadow/actions) · [Build from source](Meadow.Portable/README.md) · [Credits](CREDITS.txt) · [Licenses](LICENSE.txt)

## Try a test build

Meadow 9.6 is in testing. The Windows package is unsigned. Live save imports, GPU behavior and some game-specific estimates still need verification. Treat automated results separately from manual playtesting and independent code review.

1. Open [Actions](https://github.com/Voridy/meadow/actions) and select a successful **Meadow Windows verification** run on `main`. Check the commit shown on the run.
2. Download the artifact named `Meadow-9.6-<commit>`. Extract it, then extract `PalCalc-Meadow-9.6.zip` into a **new writable folder**. Keep the old installation.
3. For an upgrade, close Meadow and copy your old `App\data` folder and any `App\meadow.defaults` and `App\meadow.order` files into the new `App` directory. Keep your original files backed up.
4. Start the top-level `Meadow.exe`. Choose **Explore offline** first or select a copy of your world and its matching player files.

## Trace a download to the code

The [Windows build](.github/workflows/meadow.yml) runs from a clean checkout. It compiles the app, runs automated checks and launches the extracted package before uploading it. Each successful run keeps its artifacts for 14 days. The workflow has read-only access to repository contents and publishes no releases.

To check your download, run this command in the folder with the inner ZIP and its `.sha256` file.

~~~powershell
(Get-FileHash -Algorithm SHA256 .\PalCalc-Meadow-9.6.zip).Hash -eq ((Get-Content .\PalCalc-Meadow-9.6.zip.sha256 -Raw) -split '\s+')[0]
~~~

Expect `True`. Match the hash to the run summary as well. Inside the package, `Test-results.txt` identifies the commit and run. `Source.zip` contains the build inputs, `SHA256SUMS.txt` lists the packaged files and `Reports` contains detailed results. This process helps you check where a build came from. It cannot establish that the code is free of defects.

## Explore the changes

| Task | Where to look |
| --- | --- |
| Find a Pal and plan a breeding route | [Finder](PalCalc.UI/Meadow/Finder.cs) · [Solver](PalCalc.Solver/BreedingSolver.cs) |
| Compare workers and choose a crew | [Scoring](PalCalc.UI/Meadow/WorkEngine.cs) · [Crew selection](PalCalc.UI/Meadow/Workforce.cs) · [Model assumptions](Notices/Changes-9.5.txt) |
| Plan upgrades and combat builds | [Soul costs](PalCalc.UI/Meadow/SoulMath.cs) · [Build search](PalCalc.UI/Meadow/BattleSearch.cs) · [Passive eligibility](PalCalc.UI/Meadow/PassiveAccess.cs) |
| Review recovery and refresh behavior | [Profile recovery](PalCalc.UI/Meadow/ProfileGuard.cs) · [Save refresh](PalCalc.UI/Meadow/RefreshCore.cs) · [Regression tests](Meadow.Audit/Stability.cs) |

## Where Meadow started

The comparison base is [PalCalc v1.23.2](https://github.com/tylercamp/palcalc/tree/e83083f33d8cb03bcf23ccfc617a97f569af2883). Its save reader, breeding solver, data model and desktop infrastructure make Meadow possible. See the [original documentation](PALCALC.md), [PalCalc MIT notice](Notices/Libraries/PalCalc-MIT.txt) and [data sources](REFERENCES.txt). The bundled maps, game assets, data and libraries have separate terms.

Meadow is independently maintained. Please report Meadow-specific problems in this repository and keep personal saves and profiles out of public reports.
