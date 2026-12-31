using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class TimetableExportWarningTests
{
    [Fact]
    public void ValidTimetableDoesNotRequireWarning() =>
        Assert.Null(TimetableExportWarning.BuildMessage([], 0));

    [Fact]
    public void ValidationErrorsProduceWarningInsteadOfBlockingExport()
    {
        var message = TimetableExportWarning.BuildMessage(
            [new("ROOM_CAPACITY", "강의실 수용 인원을 초과했습니다.", true)], 0);
        Assert.Contains("오류 1건", message);
        Assert.Contains("강의실 수용 인원을 초과", message);
        Assert.Contains("계속 내보내시겠습니까", message);
    }

    [Fact]
    public void StagedClassesWarnThatOnlyPlacedClassesAreIncluded()
    {
        var message = TimetableExportWarning.BuildMessage([], 2);
        Assert.Contains("미배치 수업 2개", message);
        Assert.Contains("현재 배치된 수업만", message);
        Assert.Contains("포함되지 않습니다", message);
    }

    [Fact]
    public void AdvisoryIssuesDoNotTriggerErrorWarning() =>
        Assert.Null(TimetableExportWarning.BuildMessage([new("PREFERENCE", "선호 시간 경고", false)], 0));
}
