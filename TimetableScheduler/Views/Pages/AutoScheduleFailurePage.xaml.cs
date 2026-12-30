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
        var issues = _context.GetReadinessIssues(force: true);
        FailureIssues.Clear();
        foreach (var issue in issues)
            FailureIssues.Add(issue);

        var errors = issues.Where(issue => issue.Severity.Contains("오류", StringComparison.CurrentCultureIgnoreCase) || issue.Severity.Contains("error", StringComparison.CurrentCultureIgnoreCase)).ToList();
        var warnings = issues.Where(issue => issue.Severity.Contains("경고", StringComparison.CurrentCultureIgnoreCase) || issue.Severity.Contains("warning", StringComparison.CurrentCultureIgnoreCase)).ToList();
        // The run's own reason (solver diagnosis or blocking input check) comes first: the readiness
        // list below only holds checklist items and may be empty or warnings-only.
        var runReason = FormatRunReason(_context.LastSchedulingFailureMessage);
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
