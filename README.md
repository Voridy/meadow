# Meadow 9.5

An unofficial revision of [Tyler Camp’s PalCalc](https://github.com/tylercamp/palcalc/tree/v1.23.2) for Windows. Meadow adds tools for planning a base, finding Pals in a save, comparing builds and tracking upgrades.

**[Browse all 154 files](FILES.md)** · [Worker calculations](Source/PalCalc.UI/Meadow/WorkEngine.cs) · [Changes to existing PalCalc files](Changes/) · [Original review ZIP](Meadow-9.5-Source-Review.zip)

## Where to start

| Feature | Source | What to look for |
| --- | --- | --- |
| Workers | [Forecast](Source/PalCalc.UI/Meadow/WorkEngine.cs) · [Crew selection](Source/PalCalc.UI/Meadow/Workforce.cs) · [Interface](Source/PalCalc.UI/Meadow/Workers.cs) | Meal timing, station uptime, partner effects and staffing across 12 jobs |
| Breeding | [Solver changes](Changes/PalCalc.Solver/BreedingSolver.cs.diff) · [Route storage](Source/PalCalc.Solver/PersistentRoutes.cs) | Search behavior and reuse of previous results |
| Save files | [Finder](Source/PalCalc.UI/Meadow/Finder.cs) · [Incremental reading](Source/PalCalc.SaveReader/SaveFile/IncrementalSaveParts.cs) | Roster lookup and refreshing a local save |
| Upgrades | [Soul calculator](Source/PalCalc.UI/Meadow/SoulMath.cs) · [Upgrade planner](Source/PalCalc.UI/Meadow/Upgrades.cs) | Material costs and training goals |
| Combat | [Build search](Source/PalCalc.UI/Meadow/BattleSearch.cs) · [Passive eligibility](Source/PalCalc.UI/Meadow/PassiveAccess.cs) | Build comparisons and available traits |
| Desktop integration | [Entry point](Source/PalCalc.UI/Meadow/Boot.cs) · [Host link](Source/Meadow.Portable/Bridge.cs) | How Meadow connects to the existing Windows application |

## Reviewing the worker revision

The [model notes](Notices/Changes-9.5.txt) explain the assumptions. The [worker audit](Source/Meadow.Audit/WorkerAudit.cs) checks them against the packaged roster. For example, the projected Kindling leader changes when a food buff expires between meals. The default 3% satiety loss per working minute is an editable estimate.

## Scope

The [file index](FILES.md) covers 104 additions and 50 modified files compared with [PalCalc v1.23.2](https://github.com/tylercamp/palcalc/tree/e83083f33d8cb03bcf23ccfc617a97f569af2883). The **Source** links show the resulting files. Each modified file also has a **Diff** link with added and removed lines.

This repository is for code review. The original ZIP contains the combined patch. Building the complete application also requires the other upstream files, data inputs, generated Trust rates, images and Windows dependencies. The ZIP and this source view omit those resources.

[Credits](CREDITS.txt) · [License terms](LICENSE.txt) · [Component notices](Notices/Libraries/INDEX.txt) · [Research references](REFERENCES.txt)

The complete application uses data from [PalSphere](https://palsphere.app) under its [data license](Notices/PalSphere-license.md). Palworld belongs to Pocketpair, Inc.
