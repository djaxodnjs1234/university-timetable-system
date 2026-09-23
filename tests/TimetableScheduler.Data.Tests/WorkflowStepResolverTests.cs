using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public class WorkflowStepResolverTests
{
    [Theory]
    [InlineData("data.courses")]
    [InlineData("data.professors")]
    [InlineData("data.rooms")]
    [InlineData("data.rules")]
    [InlineData("data.excel")]
    [InlineData("data.issues")]
    [InlineData("project.readiness")]
    // 편성 데이터 화면은 모두 1단계입니다. 하나라도 null 이면 흐름 도중 헤더 단계 표시가 사라집니다.
    public void EveryDataEntryScreenIsStepOne(string routeKey) =>
        Assert.Equal(1, WorkflowStepResolver.Resolve(routeKey));

    [Fact]
    public void RoutesOutsideTheWorkflowHaveNoStep()
    {
        Assert.Null(WorkflowStepResolver.Resolve("project.list"));
        Assert.Null(WorkflowStepResolver.Resolve("settings.app"));
        Assert.Null(WorkflowStepResolver.Resolve(null));
    }
}
