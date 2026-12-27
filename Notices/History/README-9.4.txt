PalCalc Meadow   /   Windows x64   /   9.4   /   December 23, 2026
=================================================================

1. Extract the entire ZIP into a fresh writable folder. Keep App next
   to Meadow.exe. You can leave Source.zip zipped.
2. Launch Meadow.exe. The desktop runtime is bundled. On a Windows
   installation without .NET Framework 4.8, open App\Meadow.exe directly.
   Some saves require the Microsoft Visual C++ x64 runtime.
3. Choose Explore offline for the reference tools, or open Local Files
   and import Level.sav to see your own Pals, storage and base locations.
   Include the matching Players directory for personal bags when available.

To bring over 9.3, 9.2, 9.1, 9.0, 8.0, 6.0, 4.5 or 3.0 preferences, close both copies. Copy the old App\data
folder into the new App folder before launch. Include App\meadow.defaults
and App\meadow.order if present. Leave the old cache and all program files
behind. The tab bar expands an existing four-, twelve- or seventeen-tab layout automatically.
Keep the original folder until you have checked the new installation.

Windows 10 1809+ or Windows 11 x64. This is an unsigned community build.
The included data is intended for personal, non-commercial use. Credit
goes to PalSphere (https://palsphere.app), Pal Atlas, PalCalc and the
contributors listed in Notices\Fieldbook.txt.

New in 9.4   /   Passive sources and combat builds
--------------------------------------------------

1. Import Level.sav and its matching Players folder, then select your player.
   A missing bag file leaves personal stock unverified. You can still use
   shared storage, enter a count in Craft or mark a reusable key in Upgrades.
   Manual Craft counts override scanned counts for that item.

2. Pick a species in Breeding. The passive list cycles through For target,
   Ready and All skills. Hover over any passive, including a disabled row,
   for the effect, donor route, acquisition method and applicable fee.
   Palpedia also has a Passive sources section for each species.

3. In Combat, choose an encounter and phase. My Pals • current scores your
   saved passives. My Pals • projected compares upgrades and possible new
   hatchlings. All species • projected includes Pals you have yet to get.

   Enable Use my passive sources only to restrict projected choices to what
   you have learned, available donor lines, held implants and gold surgery.
   Enable Upgrade this individual only in My Pals • projected to avoid plans
   that require a replacement Pal. Combine both to restrict direct changes
   to the implants you have and gold-only services. Check gold separately.

4. Rank by balanced damage and durability, sustained damage, survival or
   opening burst. Switch on teachable fruits to expand the moves available.
   The default projection uses Lv 80, max IVs, four stars, Trust 10 and
   +20 combat souls. Change level and Trust under Damage assumptions.

5. Plan this team checks disposable stock across the lineup. For a breeding
   target, use Find path to check all desired traits and parent combinations
   together. The source labels check each passive separately. Gold caps and
   excluded surgery settings apply to the breeding solver.

Reports includes the complete compatibility matrix, sources and combat
rankings. See Notices\Changes-9.4.txt for scoring details, references and
limitations. Test-results.txt summarizes the checks for this release.

Earlier release notes
=====================

New in 9.3   /   Breeding targets and crew planning
---------------------------------------------------

Open a save and select your player. Set breeding target opens a fresh draft
in Breeding. You can inspect and edit it before starting a search. Switching
builds replaces the unsaved draft. Your previous saved paths remain available.

  * Workers. Select a ranking or a crew member and click Set breeding target.
    The draft uses that row's passive build. It starts with any gender, zero
    IV minimums and no attack requirements. Worker levels, stars, Trust and
    souls belong in Upgrades. Alpha requests are flagged for you to verify
    in game. The solver cannot promise an Alpha hatch.
  * Combat and Goals. Selected moves stay visible alongside passives.
    Level-up moves show their levels. Teachable moves show Skill Fruit.
    Use Require at hatch to insist on an inheritable move even when you
    could learn it later. Inheritance-only moves are required automatically.
    Unobtainable combinations display a warning. A saved path shows these
    details under Target build and combat moves.
  * Current teams keep the actual passive set of each Pal. Different builds
    are separate goals. For a 9.2 goal missing its passives, click Set
    breeding target. Meadow tries the assigned IDs in your selected roster
    and offers a choice when those Pals have different builds. If the Pals
    are gone, make a fresh plan from Combat.
  * Pal Finder copies the individual's passives and equipped moves. Palpedia
    starts with the species alone. Both actions use the selected player.
    The offline guide has no save roster to breed from.

Workers > Build a crew > Breed entire crew opens a new plan in Goals.
Review matches, support seats and missing workers, then use Solve breeding
paths. One search runs at a time. Repeated builds use a per-copy estimate.
Stop queue cancels the active search and leaves completed estimates intact.
Each plan reserves its own Pals and supplies. An owned Pal can still be a
parent when a new copy is needed. Workers on expeditions are skipped when
filling crew seats.

Optimize breeding cost is optional and initially off. Enable it in Breeding,
the crew view or Goals. In Breeding, open Settings > Breeding cost and
implants to adjust the gold limit per path. In Goals, expand Breeding and
surgery. Zero allows free surgery only. Your excluded surgery passives stay
excluded. Use the matching Players folder for bag inventory where available.

  * With this enabled, Meadow checks reusable implants, disposable stock,
    unlocked implants and Craft overrides. In Goals the two inventory
    checkboxes control the sources. It reserves exact workers first and
    considers permitted surgery on existing Pals before breeding.
  * It ranks returned paths by breeding steps, estimated eggs, special
    cakes, disposable implants, surgery gold and time, in that order.
    This takes priority over Fastest first while enabled. Search limits
    still apply. The queue shares stock in plan order. A repeated route
    must have enough disposable items for all missing copies in that row.
    Separate rows can model different approaches to the same build.
  * Estimates are planning aids. Re-solve after changing stock, costs or
    roster. Meadow does not edit game saves, spend items or breed in game.

Earlier version notes  /  9.2   /   Workers and desktop fixes
-------------------------------------------

Open Workers, select Handiwork and choose All species. Turn on Min/Max
and set Facility context to Automatic by role for the workshop comparison.

  * Regular and Alpha Sekhmet have separate entries in Handiwork and
    Mining. My Pals reads each individual's Alpha flag in both current
    and projected mode. A regular Sekhmet stays regular after training.
    You can search for either "Alpha Sekhmet" or "Sekhmet Alpha".
  * Four-star Alpha Sekhmet leads the default workshop comparison.
    Desert Empress increases her own workshop efficiency by 400%.
    The regular form gets 60% at four stars. Either provides up to 40%
    extra work speed to Anubis. Base Pal Bonuses controls that support.
    It leaves personal station effects intact.
  * The "4★ Alpha beyond workshops" switch starts on. Mining and
    non-workshop crafting are reported interactions that may change
    by game version. Turn it off for a workshop-only scenario. For
    weapons, choose Weapon line to compare Ribbuny Botan as well.
  * Partner settings lets you compare adding the skill to passive
    speed with the default multiplied factors. The Handiwork winner
    stays the same under either default four-star comparison.
  * Min/Max compares sustained output for all 12 jobs. Effective level
    already determines tier power. Movement breaks output ties and
    natural suitability breaks remaining ties. Disable Min/Max for
    natural level first. Transport uses capacity and active time.
  * Choose Ancient Kitchen for a level 6 minimum in each of Kindling
    and Handiwork. Each role needs a separate worker. A helper can
    contribute the last level only if the helper is present in a crew.
    Check availability and actual assignments in your world.

Scores are relative to the best modeled output in the current role.
Adjust food, feed time, night, SAN loss and recovery to match your base.
A high appetite can save recovery time when meals restore enough SAN.
The model estimates production. Small differences can reverse in play.
For the top five in every role and timing comparisons, see Test-results.txt.
Notices\Planning.txt explains assumptions and references.

Desktop and performance
-----------------------

  * Palpedia and Items retain their displayed results and scroll position
    when you switch back. The tab bar reuses existing controls.
  * The browser indexes loot relationships and builds only the visible
    map results. Worker text searches reuse the calculated rankings.
  * Coordinate searches keep minus signs. Map links clear unrelated
    filters, and changing time or region keeps the selected species.
  * Fixed small-window hints and expander styling. Update requests have
    a deadline that covers reading the response.
  * The package includes the full source archive and regression results.
    Breeding calculations and game saves are unchanged.

Earlier version notes  /  9.1   /   Wiki links
---------------------------

Select View on Wiki to open the English Palworld Wiki in your default
browser. Your selection, filters and open plans stay in Meadow. This
works without a wiki import or a wiki.gg account. No background access
is needed for links. Opening a website requires a connection.

  * Search, Wiki, Palpedia and Items show Wiki home when the search box
    is empty. Type a phrase and select Search wiki to search the web
    edition even if the offline catalog finds nothing.
  * View on Wiki opens the selected topic. For items and skills, the site
    tries an exact title and may display search results. Meadow guides
    link to related game topics. Golden Chikipi and Flower Gumoss link
    to their species pages. The site controls page availability.
  * Right-click a blue wiki button to copy its URL or search by topic.
    If Windows cannot launch the browser, you can copy the link instead.
  * Right-click any Pal in a breeding tree or Pal Finder. You can also
    expand an individual in Finder. The link uses the species name only.
  * Wiki buttons also appear on related cards in Workers, Craft, Combat,
    Upgrades, Palbox, Map, Goals, Economy and Expeditions.
  * On imported articles, View on Wiki opens the latest article.
    View saved revision opens the historical version when the article
    includes a valid revision number. Copy attribution remains available.

The site receives the page title, revision ID or search words you choose
to open. Meadow does not include player IDs, nicknames, private map labels
or save paths in species links. The offline library and optional Data
Center features are unchanged. The complete external wiki is not bundled.

Earlier version notes  /  9.0   /   Cumulative update
------------------------------------

Keep your old copy until you have checked your settings and goals.
If you copy App\data from an older version, leave fieldbook.meadow and
previous.meadow behind to start with the new chest and quest data.
Data Center > Restore bundled also switches editions on the next launch.
Copy your own wiki.json and workspace files if you already use them.
All data tools work locally. Connecting Meadow to a game server remains
out of scope. Nothing here writes changes to a Palworld save.

Where to start

  Goals       Open a plan with a missing Pal and choose Solve & budget.
              For a team use Solve breeding paths. The queue creates one
              new breeding search per eligible objective. Save an open
              draft first. The search uses your player and solver settings.
              View the steps on each goal and the combined supply budget
              under Source and Make. Stop queue cancels the current job.

  Items       Search for Glistening Ancient Relic and open the World Tree
              Chest map or route. Search for a schematic for other tables.
              On a chest card record a find. The item's own page then lists
              your observed coordinates separately from regional candidates.

  Routes      Set climb speed, continuous flight time and recharge time in
              seconds. For timed stops enter day and night lengths in real
              seconds, and time since dawn. Zero leaves a limit disabled.
              On a map point override an unknown or mixed spawn window.
              Save here affects one point. All local habitats of this Pal
              applies your rule throughout the selected map.

  Workers     Use Calibrate from a timed trial to set food, SAN, bath and
              trip time. Optional before and after readings estimate the
              work bonus per Trust level. Crew planning now evaluates the
              available support subsets for each trial assignment.

  Production  Choose Cake, set a rate and press Full chain. Turn on Pause
              recipes on shortage. You can now see whether Wheat runs out
              first and how much Cake remains achievable. Use direct inputs
              if buying Flour separately. New recipes are linked. Older
              independent rates stay independent. Clear and rebuild a
              copied plan to convert it, avoiding duplicate demand.

  Combat      Select a passive search in 9.4. Open Fight timer
              and live sample to compare measured damage against the time
              left. Select the appropriate boss phase. A shift requires a
              new HP reading. Imported current Pals keep their own traits.

  Expeditions Inspect a route and record trip totals. The ranking recomputes
              the mean from matching runs. Include empty returns. Other
              routes keep their modeled estimates. In Economy, record an
              actual payout or compare an estimate using recipe inputs.

Other changes

  • Data Center accepts checksum-verified strategy data alongside the
    six previous tables, supports incremental patches and rollback, and
    can check PalSphere for compatible updates without a custom URL.
    Daily checking is optional. A custom HTTPS URL selects Meadow packs.
  • Wiki includes the 21 guides and 186 additional offline reference pages
    generated from the catalog. Read an English MediaWiki XML or .xml.gz
    export, or try the optional sync. A full external wiki is not bundled.
  • 24 chest tables link 526 items to possible loot sources. 1,483 chest
    pins have regional leads. 47,876 points have a reference time window.
  • Matching hatch history displays measured rates and 95% Wilson
    intervals, including an upper bound when the target has never hatched.
  • Upgrades and Goals use a partial star credit where the reader finds
    a valid value. The individual quote accepts a manual correction.
  • Progress links 597 technologies and 98 quests to unique save IDs.
    Matching character files add capture history, selected milestones
    and exact map-flag matches. Keep manually recorded progress as needed.

Read Notices\Changes-9.0.txt for data sources and remaining limits.
The 9.0 release included GPU and 100-million-pair filter checks. The version notes below describe earlier releases.

Earlier version notes  /  8.0   /   Phases 23 through 27
--------------------------------------

This release carries forward the existing solver, player selection,
refresh controls, Pal Finder, training tools, Fieldbook, maps and routes.
Use the down arrow on the tab bar to reach all 22 tools. Explore offline
opens 18 tools without a save. With an old layout the new tabs appear at
the end. Drag a tab or use the wrench to change its position.

23   Combat
     Pick a boss and phase. Choose My Pals for a team from the selected
     roster or All species for a projected army. Up to 50 Pals can occupy
     a raid lineup. A tower party has five slots and one active fighter.
     Restrict repeated species with Species cap. Search narrows the pool
     before assignment. Teachability, passive search and alternative
     phases are separate controls. Recalculate after editing numbers.

     Plan this team saves the lineup, move sets and applicable summoning
     item. Copy lineup includes locations for individual Pals.
     Damage and durability are comparative estimates. Check the model
     panel before treating the rankings as a build recommendation.

24   Expeditions
     Choose an item to compare mean drops per hour across 19 destinations.
     Choose a team from your roster, model fully built copies or enter
     the station's firepower. The type quota is filled first. A run can
     meet power and type requirements while its story unlock is pending.
     Use the Team button to review the exact selection. Each estimate
     assumes you can use the team for that one route.

     Economy
     Compare 694 item and Pal offers. Filter by currency or seller.
     Enter a quantity, actual discount, wallet balance or earning rate.
     Use the bounty and Mimog shortcuts to plan runs. For farm profits
     enter the vendor payout, material costs, throughput and overhead.
     Base value percentages are a fallback. Verify sale prices in game.

25   Progress
     Review the Paldeck, blueprints, 84 achievements, 125 quests, 603
     technology entries, 168 research projects, expedition unlocks and
     mapped collectibles. A scan shows currently held Pals and schematics.
     Remember visible records those matches permanently for this selection.
     Check other milestones by hand. The status filter can isolate gaps.
     Use Add to goal on a research project to include its ingredients.

26   Goals
     Make a plan from an army, an expedition, a purchase or a blank list.
     On a solved breeding tree use the list icon next to Detailed tree
     to budget regular and special cakes and include breeding pairings.
     Add items, Pals, travel stops, milestones or free text. Add to goal
     uses the active plan. Set quantity applies the left-hand quantity
     to a specific objective. Each named plan has its own inventory budget.

     Source lists shortages across the entire plan. Make lists the gross
     recipe outputs. Goals applies your Craft recipe choices, stock
     overrides and surplus ingredients. Follow links to maps, offers,
     expeditions and breeding. The Pal training option estimates copies,
     cakes, IV fruits and combat souls. Manually completed tasks release
     their reserved supplies. Copy plan exports a plain-text checklist.

27   Release checks
     Test-results.txt covers the clean launch, regression checks, timings
     and offline rebuild. Notices/Strategy.txt explains the data sources,
     estimates and limits. Source.zip includes the Windows build scripts
     and all Meadow code. No connection to the game server is required.

Included 6.0 tools
----------

The down arrow near the right end of the tab bar lists every tool.
Your existing tab order stays intact when imported. New tabs follow
your old ones. Drag a tab or use the wrench to move it.

18   Palbox
     Choose the player first. Compare repeated species, matching builds,
     valuable traits and collection gaps. The review holds back occupied,
     favorite, invested, high-IV and unusual Pals. Adjust the threshold
     and pin individual keepers. Pins belong to this selection in Meadow.
     A candidate is a suggestion to inspect in game. Meadow does not
     lock, release, condense or write to any Pal in a save.
     Right-click an owned Pal in Finder to review its species. The
     breeding tree also offers individual upgrade plans for owned parents.

19   Mutations
     Select parents, a facility, cake, Victor and a target. Check the
     ordinary offspring before estimating the mutation branch. Set the
     time per lay and number of pairs to match your world. Expected
     counts and confidence thresholds describe many runs. You can miss
     a target even past the 95% mark.
     For Golden Chikipi the initial example is Jetragon x Jetragon at
     the Ancient Hatchery. Edit the conditional rates for your results.
     Unknown eligibility stays blank. You can still log real hatches.
     A batch of ten with two mutations, one Radiant and no target uses
     10, 2, 1, 0. An ordinary hatch never counts as a Radiant target.
     Undo removes the last entry in the selection's whole log. Copy log
     exports the batches as a tab-separated table.

20   Upgrades
     Start with a species or open one individual from Palbox, Finder,
     Workers or a breeding tree. Targets below current values never
     refund materials. Partial copies are progress toward the next
     star, entered manually. The Trust override is in points.
     A plan from Workers brings in the chosen role, training targets
     and passive set. It leaves combat IV and soul targets at zero.
     Select reusable implants already unlocked on your Surgery Table.
     Scanned reusable items count automatically. Confirm actual surgery
     availability and fees in game, especially for disposable implants.
     The cost report includes direct soul amounts and an alternative
     after conversions. Use one accounting method at a time.

21   Workers
     Select any of the 12 roles. All species compares theoretical builds.
     My Pals / current uses imported traits and estimated work levels.
     My Pals / projected tests the same individuals with your upgrade goals.
     Min/Max off prioritizes the natural role level. Turning it on puts
     effective level and sustained output first. Movement decides equal
     output before natural level in the optimized view.
     Base Pal Bonuses is independent. A Watering comparison shows the
     difference between solo Jellroy and Jellroy with Jelliette. Compare
     ranks and extra slots in the top card. Click a result to inspect its
     build and available alternatives. In a narrow window choose Build
     details to jump below the table.
     Set food, station, partner effects, training goals and base timing.
     Edit Workforce targets before selecting Build a crew. Use Forecast
     supplies to carry its meal demand into Production. A support-only
     seat can be shared across multiple roles. The crew plan assigns
     work in Meadow only. Check station access and pathing in game.

22   Production
     In Supply plan, search for Cake and try 100 requested per hour.
     Direct inputs uses Flour as an input. Full chain also schedules
     the Mill and adds Wheat demand. Each click adds another run.
     Edit an item and use Set rates to replace its combined rates.
     Change recipe choices in Craft. Rebuild your plan after changing
     methods. The first declining resource is shown with time to empty.
     Enter a stock override for one base or clear it to use scanned totals.
     Food budget uses the last allocated crew or a manual count and rate.
     Include other uses separately. Avoid entering the same meals twice.
     For Electricity, set output and stored energy, then add devices.
     Use active time percentages for equipment with intermittent loads.
     Compare average and simultaneous demand.
     Measured trends compares inventory across saved timestamps. A scan
     cannot generate an earlier sample. Leave Meadow running or reopen
     the same save and player selection after the next world save.

See Notices\Planning.txt for formulas, assumptions, data sources and
known limits. Keep the new App\data folder to retain plans and history.

Included 4.5 tools
-------------------

12   Offline catalog and updates
     Press Ctrl+K to search. Choose a category, use the pin button to
     remember an entry, or enter signed coordinates. Use the arrows or
     mouse wheel over the tabs to reach additional tools. The wrench
     opens the existing tab editor inside a world.

     Data Center lists counts and versions. Verify checks the pack.
     Install .meadow takes a local full or incremental update. A direct
     HTTPS pack address and daily checks are optional. No public feed
     or server has been set up. Restart after an update. Roll back reads
     the previous edition. Restore bundled switches to the shipped data.
     Pack changes affect the reference tools, leaving breeding rules,
     the app binary and map backgrounds unchanged.

13   Palpedia and Wiki
     The release contains 301 profiles, 500 skill entries and 21 guides.
     A profile links to available portraits, work levels, partner effects,
     reported drops, learned skills, known variants and map records.
     In a world, Find Pal and Breed use the current player selection.

     For more articles use Data Center > English wiki text. Import an
     English Palworld Wiki MediaWiki Special:Export XML file, or supply
     your public wiki.gg username for the optional online API contact.
     The latter uses one request at a time and saves checkpoints. A later
     run can resume. Text indexing skips redirects and non-article pages.
     Templates, tables, images and markup may be simplified or omitted.
     This package contains the local reference and original guides.
     It does not contain a complete copy of the wiki.gg website.

14   Map
     Choose Palpagos or World Tree, then pick a layer. Drag to pan and
     scroll to zoom. Right-click for a local pin. Click an entry for
     coordinates, recorded elevation, habitat radius and route actions.
     Enter X, Y with a comma to jump to a point. In crowded views, zoom
     in to separate pins. The list includes points hidden by clustering.
     There are 11,097 marked locations and 57,335 habitat records.
     The latter represent possible areas, without encounter time windows.

15   Routes
     Start here on a map pin sets the origin. Choose a goal or mix
     locations in Custom. For a bounty reward, enter tokens already held
     or use scanned tokens. Normal bounties cover 32 mapped targets.
     Choose a return leg to the settlement, flight speed, encounter time,
     visit cooldown and warp loading time. Mark visited to skip stops for
     a chosen period. Lock unavailable travel points on their map cards.

     The planner selects promising next stops and shortens crossings.
     It estimates flight in a straight line on the horizontal plane.
     Routes are heuristic. Terrain, stamina, time of day and live game
     state are unknown. Visit cooldowns are personal timers. Chest and
     aura layers are scouting leads. A pin cannot predict a loot roll.
     A mixed route uses one estimated yield for all included stops.

16   Items and storage
     The pack has 2,537 item IDs, including grades and recipe references.
     A scan links containers to selected players and their guild bases.
     Guild storage is counted once. Production machines holding stacks
     are included. Open a location to inspect its slots on the base grid.
     North is up. A gold marker identifies the center. Check height for
     stacked floors. Shared storage and bags have no unique chest position.
     A lone Level.sav may lack personal bag links. Use F5 after a save
     changes, or Scan to reread items. No game save is written.
     Base values in cards are internal values, not guaranteed sale prices.
     The source data lacks some drop, entity and station associations.

17   Craft
     Choose a product or use Plan order on an item. Enter the quantity,
     choose a stock location, and set alternate methods or Gather or buy.
     Use Enter or Recalculate after editing amounts. Finished-product
     deduction is optional. Overrides replace scanned quantities and stay
     with this world until cleared. The 1,434 methods cover 1,421 products.
     The planner handles surplus, shared materials and conversion cycles.
     The effective work rate is a calibration input. Time assumes one
     queue. Actual staffing, bonuses, travel and breaks can change it.
     Find opens item sources. Route opens the supported source layer.

Storage and privacy
-------------------
The app uses the existing 4 GB budget for managed files. Pack input is
capped at 64 MB and imported article storage at 128 MB. Nothing runs on
a game server. Optional online features send an update request or a wiki
request. The online wiki contact is sent in the user agent. Keep the data
and cache folders private. Local imports, scans and saves stay on the PC.

Rebuilding
----------
The modified source is in Source.zip. Use Meadow.Portable\README.md in
that archive for the offline build with the bundled runtime or details
of a regular SDK publish. Benchmarks.txt and Soul-audit.txt are historical
3.0 references. See Test-results.txt for this release's checks.

Included 3.0 tools and settings
------------------------------

7   Search performance
    Full and Shortest can reuse identical pair checks in a single CPU
    search. Every surviving pair still goes through the usual PalCalc
    calculations. The temporary bits take at most 4 MiB per indexed grid.
    See the 3.0 Benchmarks.txt for complete searches and a separate screening test.

8   Tabs
    Open a world and switch among Breeding, Pal Finder, Soul Calculator
    and Settings. Tabs stay open during the session and a search can keep
    running while you use another tool. Drag to reorder. Use the wrench
    to rename, hide or restore tabs, choose icons, change the display
    style and set the startup tab. Layout and player choice are stored
    locally. A hidden tab can temporarily appear when opened by an action.

9   Pal Finder
    The current player selection applies automatically. To change it,
    use the player menu above the workspace. Finder searches all physical
    locations for the selected players. Breeding storage exclusions still
    apply to breeding. No unselected player suggestions are shown.
    For exact individual lookup, right-click an owned node in a simple
    or detailed tree and choose Find Pal. A planned child or wild catch
    offers a species search. If a record is missing, Meadow leaves the
    result empty instead of substituting another individual.
    Search by nickname, species, number, skill or location. Use commas to
    require several skills together. Filter or sort, click for details or
    check multiple rows. Select results includes all matching pages.
    The star contribution to work levels is an estimate. You can turn
    it off. The bundled species data comes from the Phase 6 snapshot.

10  Soul Calculator
    Right-click a Finder row for Calculate Souls, or check several rows
    and choose Calculate Souls at the top. Set one goal per stat. Ranks
    come from each Pal in the save. Enter soul stock once for the group.
    Manual mode also opens from the world picker without importing a save.
    Combine and crush is the default. Select Crush only for the original
    tool's inventory rules. See Soul-audit.txt for the formula and examples.

11  Save handling and desktop checks
    This release refreshes old reader caches and matches Pals by save
    identity across refreshes. The package contains a clean Windows build,
    the source, test notes, benchmark results and notices. Your own saves,
    temporary tests, inventory and private settings stay out of the package.

Refresh
-------
The first time, open Local Files, add Level.sav and open the planner.
Keep the save at a stable path. When copying from elsewhere, replace
that copy with your newer save. Meadow does not download anything from
your game server or modify the original save. Keep Players and LevelMeta
beside it if available. Local Steam saves work too.

Refresh Level.sav (F5) stays at the top of the planner. Auto starts off.
Choose Auto or Settings > Level.sav refresh to enable it and set 5 to
86,400 seconds. Default is 60. The first scheduled check reads the
current save. Later checks compare names, sizes and modification times.
Force a read with F5 if you replaced a file but preserved its metadata.
The timer starts only in an open standard save. Virtual and Xbox saves
use their original reload function. It pauses for menus and searches.
The current roster stays in use if parsing fails or the files change
during reading. Search results remain available. Rerun to update them.
A save with zero Pals replacing a populated roster needs a fresh import.
Reopen last import on startup defaults on. Clear the checkbox to start
in the world picker. This keeps your list of registered saves.
To move an existing Meadow setup, close both copies and COPY App\data
and the App\meadow.defaults and App\meadow.order files (if present)
to the same paths in the new folder before first launch. Keep a backup.
Do not overwrite the new program files. No migration is required to
start fresh. Skip App\cache during migration. Each build can run independently.

Breeding search and performance
--------------------------------
Open the workers menu above the results, or choose Settings > Search,
CPU, GPU and cache settings. Changes apply to new jobs.

Choosing a search
-----------------
Full is the default. The solver works backward from your target and
estimates how many breeding steps each possible partner still needs.
It skips pairs that cannot fit the remaining generations, total steps,
wild captures or gold budget. It keeps the usual PalCalc inheritance,
surgery, attack, IV, Special Cake and effort calculations for survivors.

Shortest starts at the least possible tree size for the species, tests
each larger step count as needed and stops at the first successful one.
Use this when you want a short chain for your exact target. For a long
chain or an impossible target, trying successive limits can take longer.
A longer chain may cost fewer eggs or less time. Use Full to compare.

Classic uses the Phase 3 search. This is separate from the Classic view
under the three-dot menu. All modes use your limits and PalCalc's own
candidate selection rules. The engine can choose different alternatives
between runs. These modes do not guarantee exhaustive enumeration.

Workers and memory
------------------
A new setup starts at Balanced, up to 14 workers. Use Gaming (8) when
playing on the same PC or enable the 8-worker cap while Palworld is open.
Background uses 4 workers, Performance 20 and All uses available logical
processors. Custom counts are limited to available CPUs. Existing custom
limits are preserved. Lowest priority is optional. Worker count affects
responsiveness and throughput. Windows determines actual CPU utilization.

The status strip shows elapsed solver time, pairs per second, process
CPU and memory. Hover or open the workers menu for counts of candidates
screened out, OpenCL pairs, managed allocations, collections and cache hits.
Allocations are cumulative. Raw routes are counted before UI simplification.
CPU, memory and garbage collections include other work in the process.

Local reuse
-----------
RAM defaults to 1 GiB. It grows on demand and keeps up to 128 recent
completed searches. Choose Off, 256 MiB or 1, 4, 8, 16 or 32 GiB.
The limit estimates retained routes. The active solver needs separate
working memory. Explicitly clearing RAM releases retained references.

The disk cache defaults to 512 MiB. Use Off, 128 MiB, 512 MiB, 1 GiB or
2 GiB. Extract Meadow on your NVMe drive to use it. Compressed results
stay in App\cache\routes-v6 across launches. Oldest entries leave first.
Maximum 512 files, each at most 16 MiB compressed or 32 MiB uncompressed.
Off stops reads and writes. Clear disk cache removes cached routes only.
Clear both caches to time a fresh search. This leaves saved plans intact.

The disk key includes the build, database, ordered selected roster, Pal
IDs, skills, traits, locations, IVs, target, bans, timings, cakes, search
limits, mode, worker count and backend selection. An exact disk hit binds
the plan to the current Pal records. Damaged entries trigger a new solve.
Cancelled searches are skipped. Treat App\data and App\cache as private.
The application never needs a server for these calculations.

The first refresh primes the save reader. After that it reuses unchanged
components of the active import, including players and external Pal storage.
It also reuses individual unchanged Pals with unique IDs. The game stores
world data in a compressed file, so changing Level.sav requires parsing
that whole component again. The other components can still be reused.
Hover over the save status for counts. F5 rereads all save components,
including files replaced without changing their size or modification time.
It clears RAM results. A matching complete route can still load from disk.

GPU prototype
-------------
CPU filtering is the default. Auto benchmarks the OpenCL filter on first
use for sufficiently large batches. It requires matching masks and over
5% lower time than the CPU filter. The GPU prototype setting skips the
speed gate and keeps correctness checks. The first real batch is checked
against CPU masks in each accelerated job. The solver falls back to CPU
when a driver is missing, a comparison fails or an OpenCL operation fails.
Small batches and Classic remain on CPU. The prototype accelerates only
pair filtering. Inheritance, tree construction and ranking stay on CPU.

Click Compare CPU and GPU with Palworld closed for the cleanest test.
Meadow favors a discrete OpenCL device. The name is shown after a
successful check. The first comparison uses 1,048,576 candidate pairs
and includes data transfer. The next comparison measures complete Full
solver runs for Wixen Noct with 32 sample parents. It warms up both paths,
alternates run order and reports medians over three timed runs for each.
The sample uses no personal data and bypasses both route caches.

After a full comparison, Auto uses the GPU only if both tests pass and
both times improve by over 5%. This decision applies for that worker
count during this session. The comparison leaves your mode unchanged.
Select Auto to use it. Running a game or changing worker count can change
the result. Results from the test environment are in Benchmarks.txt.


Planning
--------
1. For a downloaded server save, select Local Files > Add Level.sav.
   Keep the Players folder, metadata and storage files beside the world
   if available. You can also select an existing Steam or Xbox world.
2. Click Open Meadow. Use Only beside the player you want. Base and
   viewing cage results require ownership. Personal containers belong
   to their associated player. Only excludes synthetic custom Pals.
   The player scope follows you into Finder and the soul calculator.
3. Choose a target by name or Paldeck number. Choose up to four passives.
   Select My Pals to search your roster by species, nickname, sex or skill.
4. Click Find path or press Ctrl+Enter. View earlier searches under Saved
   paths. Drag to pan, use the wheel to zoom, and click Fit to recenter.
   Detailed tree opens the built-in PalCalc result for the selected path.

Options
-------
The Settings dropdown opens the breeding rules, search limits, CPU, surgery, server
timings, farm and Palbox options. Target options opens gender, attacks,
passive presets, optional traits and minimum IVs. Press Escape to close
a menu. The three-dot menu contains Classic view for other PalCalc tools.
Use Back to Meadow to return.

On first use the planner starts with owned Pals, owned passives and
Special Cake allowed for passives. The initial order is fewest breeding
steps among PalCalc's results. At equal step counts, routes using Special
Cake for every breeding step come first, then shorter estimated time.
PalCalc can still return normal-cake steps. The tree shows which cake to
use. Click the result ordering button to switch to fastest estimated time.

This build uses the supplied PalCalc 1.23.2 source and embedded game
data. Check your breeding times in Settings. The result order sorts
routes found by PalCalc within its configured limits.

Storage
-------
The App folder has a 4,000,000,000-byte write budget for Meadow-managed
storage, including published runtime files, roster cache, plans, settings,
temporary writes, backups and the optional disk cache for routes.
When blocked, close the app and move old App\cache data elsewhere.
Keep App\data private. Explicit exports, your own saves, other copies
and Windows-managed memory or crash files are outside this budget.

