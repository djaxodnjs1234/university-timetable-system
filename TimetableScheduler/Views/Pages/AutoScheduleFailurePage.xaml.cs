using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AutoScheduleFailurePage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    public ObservableCollection<ReadinessIssueDisplayRow> FailureIssues { get; } = new();

    public AutoScheduleFailurePage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        var wasCancelled = string.Equals(_context.CurrentSchedulingRun?.Run.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);
        var runErrors = _context.CurrentSchedulingRun?.Logs
            .Where(log => log.Level == "ERROR")
            .OrderBy(log => log.Sequence)
            .Select(log => log.Message)
            .ToList() ?? new List<string>();
        var generationErrors = runErrors.Where(message => message.StartsWith("후보 ", StringComparison.Ordinal)).ToList();
        if (generationErrors.Count == 0)
            generationErrors = runErrors;
        var issues = _context.GetReadinessIssues(force: true)
            .Where(issue => issue.Severity is "오류" or "경고")
            .ToList();
        FailurePageHeader.Title = wasCancelled ? "자동 편성을 중단했습니다" : "시간표 후보를 생성하지 못했습니다";
        if (wasCancelled && issues.Count == 0 && generationErrors.Count == 0)
        {
            FailureIssues.Clear();
            FailureInfoBar.IsOpen = false;
            FailureStatusBadge.Value = "사용자가 중단했습니다";
            FailureStatusBadge.Variant = "Info";
            FailureDetailText.Text = "사용자가 자동 편성 실행을 중단했습니다.";
            FailureGuidanceText.Text = "중단은 준비 문제 건수에 포함하지 않습니다.";
            FailureRunLogText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            FailureIssueListView.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            FailureEmptyState.Title = "오류가 없습니다";
            FailureEmptyState.Description = "사용자가 실행을 중단했습니다. 확인할 오류는 없습니다.";
            FailureEmptyState.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            return;
        }

        if (generationErrors.Count > 0)
        {
            FailureIssues.Clear();
            FailureInfoBar.IsOpen = true;
            FailureInfoBar.Severity = InfoBarSeverity.Error;
            FailureInfoBar.Message = "자동 편성 실행 중 오류가 발견되었습니다. 아래 생성 로그에서 내용을 확인하세요.";
            FailureStatusBadge.Value = $"편성 오류 {generationErrors.Count}건";
            FailureStatusBadge.Variant = "Error";
            FailureDetailText.Text = "자동 편성 실행과 후보 검증 중 발견한 실제 오류입니다.";
            FailureGuidanceText.Text = "입력 조건과 생성 결과를 확인한 뒤 다시 시도하세요.";
            FailureRunLogText.Text = string.Join("\n", generationErrors.Select(SchedulerDisplayText.UserFacingSchedulerText));
            FailureRunLogText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            FailureIssueListView.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            FailureEmptyState.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            return;
        }

        FailureIssues.Clear();
        foreach (var issue in issues)
            FailureIssues.Add(issue);

        var errors = issues.Where(issue => issue.Severity.Contains("오류", StringComparison.CurrentCultureIgnoreCase) || issue.Severity.Contains("error", StringComparison.CurrentCultureIgnoreCase)).ToList();
        var warnings = issues.Where(issue => issue.Severity.Contains("경고", StringComparison.CurrentCultureIgnoreCase) || issue.Severity.Contains("warning", StringComparison.CurrentCultureIgnoreCase)).ToList();
        // The run's own reason (solver diagnosis or blocking input check) comes first: the readiness
        // list below only holds checklist items and may be empty or warnings-only.
        var runReason = FormatRunReason(_context.LastSchedulingFailureMessage);
        FailureInfoBar.IsOpen = runReason is not null || issues.Count > 0;
        FailureInfoBar.Severity = runReason is not null || errors.Count > 0 ? InfoBarSeverity.Error : InfoBarSeverity.Warning;
        FailureInfoBar.Message = runReason is not null
            ? $"실패 원인: {Headline(runReason)}"
            : issues.Count == 0
                ? "현재 보고된 준비 문제가 없습니다. 자동 편성 화면으로 돌아가 실행하세요."
                : $"{issues.Count}건의 준비 문제가 안정적인 자동 편성을 막고 있습니다. 차단 문제를 먼저 해결하세요.";
        FailureStatusBadge.Value = runReason is not null
            ? "생성 실패"
            : issues.Count == 0 ? "현재 문제 없음" : $"오류 {errors.Count}건, 경고 {warnings.Count}건";
        FailureStatusBadge.Variant = runReason is not null || errors.Count > 0 ? "Error" : "Success";
        var checklist = string.Join("\n", issues.Take(5).Select(issue => $"{issue.Title}: {issue.ResolutionHint}"));
        FailureDetailText.Text = runReason is not null
            ? issues.Count == 0 ? runReason : $"{runReason}\n\n준비 상태 점검 ({issues.Count}건)\n{checklist}"
            : issues.Count == 0 ? "이전 실행에서 DB에 남은 실패 기록이 없습니다." : checklist;
        FailureRunLogText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        FailureGuidanceText.Text = wasCancelled
            ? "실행 중단과 별개로 발견한 입력 문제입니다. 관련 입력을 확인하세요."
            : "영향을 받은 입력 데이터를 수정하고 준비 상태를 다시 확인한 뒤 자동 편성으로 돌아가세요.";
        if (issues.Count == 0)
        {
            FailureEmptyState.Title = "오류가 없습니다";
            FailureEmptyState.Description = "확인할 입력 오류나 경고가 없습니다.";
        }
        FailureEmptyState.Visibility = issues.Count == 0 ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        FailureIssueListView.Visibility = issues.Count == 0 ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
    }

    private static string Headline(string reason)
    {
        var lines = reason.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        return lines.Count > 1 && lines[0].EndsWith(':')
            ? $"{lines[0]} {lines[1].TrimStart('-', ' ')}"
            : lines[0];
    }

    private static string? FormatRunReason(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return null;
        var text = message.Trim();
        if (text.StartsWith("INFEASIBLE:", StringComparison.Ordinal))
            text = "조건을 모두 만족하는 시간표가 없습니다. " + text["INFEASIBLE:".Length..].Trim();
        return text;
    }
}
