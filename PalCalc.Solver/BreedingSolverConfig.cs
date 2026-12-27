using PalCalc.Model;
using PalCalc.Solver.Processing;
using PalCalc.Solver.ResultPruning;

namespace PalCalc.Solver;

public sealed class SolverStateController(CancellationToken cancellationToken = default)
{
    internal SearchStyle Style {get;init;}=SearchStyle.Reference;
    internal ComputeMode Compute {get;init;}=ComputeMode.Cpu;
    internal bool TestSoftware {get;init;}
    internal int ActiveBudget;
    internal long Rejected,GpuPairs;
    internal string Backend="CPU";
    internal void ResetMetrics(){Rejected=GpuPairs=0;Backend="CPU";ActiveBudget=0;}
    private volatile bool isPaused;
    public ThreadPriority WorkerPriority { get; init; } = ThreadPriority.BelowNormal;

    public CancellationToken CancellationToken { get; } = cancellationToken;
    public bool IsPaused => isPaused;

    public void Pause() => isPaused = true;
    public void Resume() => isPaused = false;

    internal void PauseIfRequested()
    {
        while (isPaused && !CancellationToken.IsCancellationRequested)
            CancellationToken.WaitHandle.WaitOne(10);
    }
}

// PalCalc creates an immutable settings snapshot synchronously on the UI
// thread. Scope Meadow's restrictions to that one request so we don't write
// temporary inventory bans into the user's global surgery preferences.
internal sealed record MeadowRunPolicy(bool NewCopy, HashSet<string> Allowed)
{
    [ThreadStatic] private static MeadowRunPolicy current;
    internal static MeadowRunPolicy Current => current;
    internal void Capture(Action start)
    {
        var previous = current;
        try { current = this; start(); }
        finally { current = previous; }
    }
}

public sealed class BreedingSolverSettings
{
    internal bool RequireNewCopy { get; }
    public BreedingSolverSettings(
        PalDB db,
        PalBreedingDB breedingDB,
        GameSettings gameSettings,
        IEnumerable<PalInstance> ownedPals,
        ResultPruningPolicy resultPruning,
        int maxBreedingSteps,
        int maxSolverIterations,
        int maxWildPals,
        IEnumerable<Pal> allowedWildPals,
        IEnumerable<Pal> bannedBredPals,
        int maxInputIrrelevantPassives,
        int maxBredIrrelevantPassives,
        TimeSpan maxEffort,
        int maxThreads,
        int maxSurgeryCost,
        IEnumerable<PassiveSkill> allowedSurgeryPassives,
        bool skipSurgeryPassivesDuringSearch,
        bool useGenderReversers,
        SpecialCakePolicy specialCakePolicy,
        bool trainPals
    )
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(breedingDB);
        ArgumentNullException.ThrowIfNull(gameSettings);
        ArgumentNullException.ThrowIfNull(ownedPals);
        ArgumentNullException.ThrowIfNull(resultPruning);
        ArgumentNullException.ThrowIfNull(allowedWildPals);
        ArgumentNullException.ThrowIfNull(bannedBredPals);
        ArgumentNullException.ThrowIfNull(allowedSurgeryPassives);
        if (!Enum.IsDefined(specialCakePolicy))
            throw new ArgumentOutOfRangeException(nameof(specialCakePolicy));

        DB = db;
        BreedingDB = breedingDB;
        GameSettings = gameSettings;
        OwnedPals = ownedPals.Where(p => p.Gender != PalGender.NONE).ToList();
        ResultPruning = resultPruning;
        MaxBreedingSteps = maxBreedingSteps;
        MaxSolverIterations = maxSolverIterations;
        MaxWildPals = maxWildPals;
        AllowedWildPals = allowedWildPals.ToList();
        BannedBredPals = bannedBredPals.ToList();
        MaxInputIrrelevantPassives = Math.Clamp(maxInputIrrelevantPassives, 0, GameConstants.MaxTotalPassives);
        MaxBredIrrelevantPassives = Math.Clamp(maxBredIrrelevantPassives, 0, GameConstants.MaxTotalPassives);
        MaxEffort = maxEffort;
        MaxThreads = maxThreads <= 0
            ? Environment.ProcessorCount
            : Math.Clamp(maxThreads, 1, Environment.ProcessorCount);
        MaxSurgeryCost = maxSurgeryCost;
        var policy = MeadowRunPolicy.Current;
        RequireNewCopy = policy?.NewCopy == true;
        SurgeryPassives = policy?.Allowed == null ? allowedSurgeryPassives.ToList()
            : allowedSurgeryPassives.Where(p => policy.Allowed.Contains(p.InternalName)).ToList();
        SkipSurgeryPassivesDuringSearch = skipSurgeryPassivesDuringSearch;
        UseGenderReversers = useGenderReversers;
        SpecialCakePolicy = specialCakePolicy;
        TrainPals = trainPals;
    }

    public PalDB DB { get; }
    public PalBreedingDB BreedingDB { get; }
    public GameSettings GameSettings { get; }
    public IReadOnlyList<PalInstance> OwnedPals { get; }
    public ResultPruningPolicy ResultPruning { get; }
    public int MaxBreedingSteps { get; }
    public int MaxSolverIterations { get; }
    public int MaxWildPals { get; }
    public IReadOnlyList<Pal> AllowedWildPals { get; }
    public IReadOnlyList<Pal> BannedBredPals { get; }
    public int MaxInputIrrelevantPassives { get; }
    public int MaxBredIrrelevantPassives { get; }
    public TimeSpan MaxEffort { get; }
    public int MaxThreads { get; }
    public int MaxSurgeryCost { get; }
    public IReadOnlyList<PassiveSkill> SurgeryPassives { get; }
    public bool SkipSurgeryPassivesDuringSearch { get; }
    public bool UseGenderReversers { get; }
    public SpecialCakePolicy SpecialCakePolicy { get; private set; }
    public bool TrainPals { get; }

    internal BreedingSolverSettings WithAttackOnlyCakes()
    {
        var settings = (BreedingSolverSettings)MemberwiseClone();
        settings.SpecialCakePolicy = SpecialCakePolicy.AttackInheritanceOnly;
        return settings;
    }
}
