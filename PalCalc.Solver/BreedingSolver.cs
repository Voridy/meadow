using PalCalc.Solver.Processing;

namespace PalCalc.Solver;

/// <summary>Runs a breeding search and reports progress on worker threads.</summary>
public sealed class BreedingSolver
{
    public event Action<SolverStatus> StatusUpdated;
    public TimeSpan StatusUpdateInterval { get; set; } = TimeSpan.FromMilliseconds(100);

    public BreedingSolverResult Solve(BreedingSolverRequest request,SolverStateController controller)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(controller);
        var s=request.Settings;
        controller.ResetMetrics();
        bool accelerated=controller.Style!=SearchStyle.Reference && s.BreedingDB.IsEmbedded &&
            s.MaxBreedingSteps is >=0 and <65535 && s.MaxSolverIterations is >=0 and <65535 &&
            s.BreedingDB.BreedingByParent.ContainsKey(request.CapturedTarget.Pal);
        using var plan=accelerated ? new ReversePlan(request,controller) : null;
        bool shortest=plan!=null && controller.Style==SearchStyle.Shortest;
        int maximum=shortest?Math.Min(s.MaxBreedingSteps,65534):s.MaxBreedingSteps;
        int limit=shortest?Math.Min(maximum,plan.Minimum):maximum;
        long earlier=0;
        while(true)
        {
            long previous=earlier;
            controller.ActiveBudget=limit;
            var run=new SolverRun(SolverRunContext.Create(request,controller),status=>{
                earlier=previous+status.TotalWorkProcessedCount;
                StatusUpdated?.Invoke(status with {TotalWorkProcessedCount=earlier});
            },StatusUpdateInterval,plan,limit);
            var answers=run.Execute();
            bool canceled=controller.CancellationToken.IsCancellationRequested;
            if(!shortest||canceled)return new(answers,canceled);
            if(answers.Count>0)
            {
                var min=answers.Min(r=>r.NumTotalBreedingSteps);
                return new(answers.Where(r=>r.NumTotalBreedingSteps==min),false);
            }
            if(limit>=maximum || plan.Minimum==ReversePlan.Infinity || s.MaxSolverIterations==0)
                return new(answers,false);
            // Test every viable step budget so intermediate lengths cannot be skipped.
            limit++;
        }
    }
}
