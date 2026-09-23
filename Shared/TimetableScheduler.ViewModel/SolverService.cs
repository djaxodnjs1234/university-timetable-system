using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;

namespace TimetableScheduler.ViewModel;

public class SolverService
{
    private readonly SemaphoreSlim _solveGate = new(1, 1);
    private readonly SchedulerInputBuilder _inputBuilder = new();

    public virtual async Task<DiverseSolverResult> SolveAsync(
        WorkspaceService workspace,
        DiverseSolverOptions options,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _solveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Cancelled();
        }

        try
        {
            var input = _inputBuilder.Build(workspace);
            return await Task.Run(() =>
            {
                return DiverseSolver.Solve(input, options, progress, cancellationToken);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Cancelled();
        }
        finally
        {
            _solveGate.Release();
        }
    }

    public virtual IReadOnlyList<RankedSolution> Rank(
        WorkspaceService workspace,
        DiverseSolverResult result,
        int topM = 10)
    {
        var input = _inputBuilder.Build(workspace);
        var schedulableCourses = SchoolFixedTimePolicy.SchedulableCourses(input.Courses);
        return SolutionScoring.Rank(result.Solutions, schedulableCourses, input.Professors, topM,
            input.ProfessorTimePreferences);
    }

    private static DiverseSolverResult Cancelled() =>
        new(
            "CANCELLED",
            Array.Empty<SolverSolution>(),
            null,
            null,
            null,
            0);

}
