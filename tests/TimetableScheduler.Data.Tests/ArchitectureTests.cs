using Assembly = System.Reflection.Assembly;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace TimetableScheduler.Data.Tests;

// Dependency rules for the shared libraries (see docs/architecture.md). Only the net10.0 assemblies
// are loaded, so these tests do not need the WinUI runtime.
public sealed class ArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(Course).Assembly;
    private static readonly Assembly SolverAssembly = typeof(ModelBuilder).Assembly;
    private static readonly Assembly ScoringAssembly = typeof(SolutionScoring).Assembly;
    private static readonly Assembly DataAssembly = typeof(SqliteRepository).Assembly;
    private static readonly Assembly ViewModelAssembly = typeof(WorkspaceService).Assembly;

    private static readonly Architecture Shared = new ArchLoader()
        .LoadAssemblies(DomainAssembly, SolverAssembly, ScoringAssembly, DataAssembly, ViewModelAssembly)
        .Build();

    [Fact]
    public void DomainDependsOnNoOtherProjectLayer() =>
        Types().That().ResideInAssembly(DomainAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(
                SolverAssembly, ScoringAssembly, DataAssembly, ViewModelAssembly))
            .Check(Shared);

    [Fact]
    public void SolverAndScoringAreFreeOfStorageAndPresentation() =>
        Types().That().ResideInAssembly(SolverAssembly, ScoringAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(DataAssembly, ViewModelAssembly))
            .Check(Shared);

    [Fact]
    public void DataDependsOnlyOnDomain() =>
        Types().That().ResideInAssembly(DataAssembly)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(
                SolverAssembly, ScoringAssembly, ViewModelAssembly))
            .Check(Shared);

    [Fact]
    public void SharedLibrariesDoNotReferenceWindowsUi() =>
        Types().That().ResideInAssembly(
                DomainAssembly, SolverAssembly, ScoringAssembly, DataAssembly, ViewModelAssembly)
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^(Microsoft\.UI|Windows\.UI|Microsoft\.Windows)(\..*)?$")
            .Check(Shared);

    // The project layers above already form a one-way chain (Domain <- Solver/Data <- Scoring <- ViewModel).
    // Inside ViewModel the feature namespaces (Editors, Grid, Pages, Services) must not form cycles.
    // The root namespace holds the shared services plus the DI composition root, which may see every page.
    [Fact]
    public void ViewModelFeatureNamespacesHaveNoCycles() =>
        ArchUnitNET.Fluent.Slices.SliceRuleDefinition.Slices()
            .Matching("TimetableScheduler.ViewModel.(*)")
            .Should().BeFreeOfCycles()
            .Check(Shared);
}
