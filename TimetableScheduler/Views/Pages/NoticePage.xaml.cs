using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class NoticePage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public ObservableCollection<NoticeDisplayRow> NoticeRows { get; } = new();

    public NoticePage()
    {
        InitializeComponent();
        Render();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        NoticeRows.Clear();

        var issues = _context.GetReadinessIssues();
        var blockingCount = issues.Count(issue => issue.BlocksSave);
        var warningCount = issues.Count(issue => !issue.BlocksSave && issue.RuleCode != "READY");

        if (blockingCount > 0)
        {
            var first = issues.First(issue => issue.BlocksSave);
            NoticeRows.Add(new NoticeDisplayRow(
                "확인 필요",
                "Error",
                $"생성 전 차단 오류 {blockingCount}건",
                $"{first.Title}: {first.Description}",
                "확인",
                AppRoute.ReadinessIssues));
        }
        else if (warningCount > 0)
        {
            var first = issues.First(issue => !issue.BlocksSave && issue.RuleCode != "READY");
            NoticeRows.Add(new NoticeDisplayRow(
                "검토",
                "Warning",
                $"검토할 경고 {warningCount}건",
                $"{first.Title}: {first.Description}",
                "확인",
                AppRoute.ReadinessIssues));
        }
        else
        {
            NoticeRows.Add(new NoticeDisplayRow(
                "준비됨",
                "Success",
                "자동 편성 준비 완료",
                "필수 입력 오류와 생성 조건 오류가 없습니다.",
                "시작",
                AppRoute.AutoScheduleSettings));
        }

        var latest = _context.Workspace.SavedTimetables
            .OrderByDescending(timetable => timetable.CreatedAt)
            .FirstOrDefault();
        if (latest is not null)
        {
            NoticeRows.Add(new NoticeDisplayRow(
                "시간표",
                "Info",
                "최근 저장 시간표",
                $"{latest.Name} · 수업 {latest.Assignments.Count}개 · {latest.CreatedAt:yyyy-MM-dd HH:mm}",
                "열기",
                AppRoute.TimetableViewer,
                latest.Id));
        }

        NoticeRows.Add(new NoticeDisplayRow(
            "정책",
            "Accent",
            "편성 정책",
            SchedulePolicyDescription(_context.Workspace.SchedulePolicy),
            "설정",
            AppRoute.SemesterSettings));

        NoticeSummaryText.Text = $"공지 {NoticeRows.Count}건";
        Bindings.Update();
    }

    private void OpenNoticeActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string actionTag })
            return;

        var (routeKey, timetableId) = NoticeDisplayRow.ParseActionTag(actionTag);
        if (!string.IsNullOrWhiteSpace(timetableId))
            _context.SelectSavedTimetable(timetableId);

        if (!string.IsNullOrWhiteSpace(routeKey))
            NavigationService.Instance.Navigate(routeKey);
    }

    private static string SchedulePolicyDescription(SchedulePolicy policy)
    {
        var lunch = policy.LunchMode switch
        {
            LunchPolicyMode.None => "점심시간 고려 안 함",
            LunchPolicyMode.BanPeriod4 => "4교시 점심",
            LunchPolicyMode.BanPeriod5 => "5교시 점심",
            LunchPolicyMode.BanOneOfPeriods4And5 => "4교시 또는 5교시 중 하루별 점심",
            _ => "기본 점심 정책"
        };
        return $"{lunch} · 자동 편성과 저장 시간표 미리보기에 적용됩니다.";
    }
}

public sealed class NoticeDisplayRow
{
    private const char Separator = '|';

    public NoticeDisplayRow(
        string severity,
        string variant,
        string title,
        string description,
        string actionText,
        string routeKey,
        string? timetableId = null)
    {
        Severity = severity;
        Variant = variant;
        Title = title;
        Description = description;
        ActionText = actionText;
        ActionTag = $"{routeKey}{Separator}{timetableId ?? ""}";
    }

    public string Severity { get; }
    public string Variant { get; }
    public string Title { get; }
    public string Description { get; }
    public string ActionText { get; }
    public string ActionTag { get; }

    public static (string RouteKey, string TimetableId) ParseActionTag(string actionTag)
    {
        var parts = actionTag.Split(Separator, 2);
        var route = parts.Length > 0 ? parts[0] : "";
        var timetableId = parts.Length > 1 ? parts[1] : "";
        return (route, timetableId);
    }
}
