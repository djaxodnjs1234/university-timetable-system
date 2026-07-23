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
        FailureErrorMetric.Value = errors.Count.ToString();
        FailureWarningMetric.Value = warnings.Count.ToString();
        FailureRuleMetric.Value = issues.Select(issue => issue.RuleCode).Distinct(StringComparer.Ordinal).Count().ToString();
        FailureTargetMetric.Value = issues.Select(issue => $"{issue.TargetType}:{issue.TargetDisplay}").Distinct(StringComparer.Ordinal).Count().ToString();
        FailureInfoBar.Message = issues.Count == 0
            ? "현재 보고된 준비 문제가 없습니다. 자동 편성 화면으로 돌아가 실행하세요."
            : $"{issues.Count}건의 준비 문제가 안정적인 자동 편성을 막고 있습니다. 차단 문제를 먼저 해결하세요.";
        FailureStatusBadge.Value = issues.Count == 0 ? "현재 문제 없음" : $"오류 {errors.Count}건, 경고 {warnings.Count}건";
        FailureStatusBadge.Variant = errors.Count == 0 ? "Success" : "Error";
        FailureDetailText.Text = issues.Count == 0
            ? "이전 실행에서 DB에 남은 실패 기록이 없습니다."
            : string.Join("\n", issues.Take(5).Select(issue => $"{issue.Title}: {issue.ResolutionHint}"));
        FailureEmptyState.Visibility = issues.Count == 0 ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
        FailureIssueListView.Visibility = issues.Count == 0 ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
    }
}
