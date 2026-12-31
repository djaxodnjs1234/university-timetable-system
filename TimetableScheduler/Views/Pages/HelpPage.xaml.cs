using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class HelpPage : Page
{
    /// <summary>
    /// Help text describes what this app actually does; the screens and button labels named here
    /// are the ones the app really shows.
    /// </summary>
    private static readonly HelpTopic[] Topics =
    [
        new("프로젝트 시작",
            [
                "프로젝트는 연도와 학기 단위의 작업 공간입니다. 교과목, 교수, 강의실, 편성 규칙과 저장된 시간표가 모두 프로젝트 안에 들어갑니다.",
            ],
            [
                "전체 프로젝트에서 ‘＋ 새 프로젝트’를 누릅니다.",
                "새로 시작 · 기존 프로젝트 복제 · Excel에서 시작 중 하나를 고릅니다.",
                "프로젝트명, 학년도, 학기를 입력하고 ‘프로젝트 만들기’를 누릅니다.",
            ],
            "복제로 시작하면 원본의 입력 데이터와 저장 시간표가 함께 복사되며, 원본 프로젝트는 변경되지 않습니다."),

        new("편성 데이터 입력",
            [
                "자동 편성은 교과목, 교수, 강의실 세 가지 입력을 모두 필요로 합니다. 시간표 준비 화면의 체크리스트에서 무엇이 비어 있는지 확인할 수 있습니다.",
            ],
            [
                "교과목 관리에서 교과목명, 담당 교수, 분반, 시수, 이수구분을 입력합니다.",
                "교수 관리에서 교수를 등록하고 수업이 불가능한 시간을 지정합니다.",
                "강의실 관리에서 강의실과 정원, 유형을 등록합니다.",
                "개설강좌 파일이 있으면 Excel 가져오기로 한 번에 불러옵니다.",
            ],
            "Excel 가져오기는 미리보기 단계에서 현재 DB를 바꾸지 않습니다. ‘데이터 가져오기’를 누른 뒤에만 반영됩니다."),

        new("자동 편성",
            [
                "자동 편성은 입력된 교과목과 제약 조건을 바탕으로 여러 개의 시간표 후보를 만듭니다. 제약이 많을수록 계산에 시간이 더 걸립니다.",
            ],
            [
                "시간표 준비에서 체크리스트 항목을 모두 완료합니다.",
                "자동 편성 설정에서 후보 수, 제한 시간, 선호 조건과 수동 교차 과목를 정합니다.",
                "‘자동 편성 시작’을 누르면 진행률과 생성된 후보 수가 실시간으로 표시됩니다.",
            ],
            "체크리스트가 모두 완료되기 전에는 자동 편성 설정으로 이동할 수 없습니다."),

        new("후보 검토",
            [
                "생성된 후보는 점수와 함께 목록으로 표시됩니다. 후보를 넘겨 가며 배치 결과를 비교한 뒤 하나를 저장합니다.",
            ],
            [
                "후보 미리보기에서 좌우 이동으로 후보를 바꿔 봅니다.",
                "총점과 위반 내역을 확인합니다.",
                "쓸 만한 후보를 저장하면 전체 시간표 목록에 추가됩니다.",
            ],
            null),

        new("시간표 편집",
            [
                "저장된 시간표는 수동 편집에서 직접 손볼 수 있습니다. 실행 취소와 다시 실행이 지원됩니다.",
            ],
            [
                "전체 시간표에서 시간표를 열고 ‘수정하기’를 누릅니다.",
                "통합 · 학년별 · 교수별 보기를 바꿔 가며 수업 블록을 옮깁니다.",
                "‘검증 실행’으로 위반사항을 확인하고 ‘완료’로 저장합니다.",
            ],
            "블럭 편집기에서 수업을 보관해 두었다가 다른 시간대에 다시 배치할 수 있습니다."),

        new("검증 및 확정",
            [
                "최종 검증은 저장이나 내보내기 전에 남은 오류와 경고를 모아 보여 줍니다. 저장을 막는 오류가 있으면 확정할 수 없습니다.",
            ],
            [
                "시간표 조회에서 ‘최종 검증’을 누릅니다.",
                "심각도, 규칙 코드, 대상으로 걸러 문제를 확인합니다.",
                "오류가 0건이면 ‘확정’으로 프로젝트의 과거 시간표로 지정합니다.",
            ],
            "확정은 나중에 취소할 수 있으며, 취소 기록도 변경 이력에 남습니다."),

        new("Excel 내보내기",
            [
                "확정했거나 저장한 시간표는 Excel 통합 문서로 내보낼 수 있습니다.",
            ],
            [
                "시간표 조회에서 ‘Excel 내보내기’를 누릅니다.",
                "파일명을 확인하고 저장 위치를 고릅니다.",
                "저장이 끝나면 파일이 자동으로 열립니다.",
            ],
            "내보내기 형식은 .xlsx 하나입니다."),

        new("프로젝트 백업·불러오기",
            ["프로젝트 하나를 파일로 백업해 다른 PC에서 이어서 작업할 수 있습니다. 입력 데이터, 편성 규칙, 저장 시간표와 변경 이력이 함께 포함됩니다."],
            ["전체 프로젝트에서 백업할 프로젝트를 선택하고 ‘선택한 프로젝트 백업’을 누릅니다.",
             "다른 PC에서 ‘프로젝트 불러오기’를 누르고 백업 파일을 선택합니다.",
             "‘새 프로젝트로 추가’를 누르면 기존 프로젝트를 유지한 채 별도의 프로젝트가 만들어집니다."],
            "같은 파일을 다시 불러와도 기존 작업을 덮어쓰지 않습니다. 프로젝트 이름이 같으면 번호가 붙습니다."),

        new("문제 해결",
            [
                "자주 막히는 지점과 확인할 곳입니다.",
            ],
            [
                "자동 편성이 실패하면 준비 상태 및 오류 해결에서 저장을 막는 항목을 먼저 처리합니다.",
                "저장 버튼이 비활성화되어 있으면 최종 검증에서 남은 오류를 확인합니다.",
                "Excel 가져오기가 실패하면 첫 시트의 필수 열 이름이 맞는지 확인합니다.",
                "이전 작업이 필요하면 전체 프로젝트에서 백업 파일을 새 프로젝트로 불러옵니다.",
            ],
            "오류가 반복되면 앱 설정의 ‘진단 기록 저장’으로 ZIP 파일을 만들어 담당 개발자에게 전달하세요. 창이 뜨지 않으면 시작 메뉴의 ‘TIMETABLE AI 진단 기록 저장’을 실행하세요."),

        new("라이선스 정보",
            [
                "앱 자체 라이선스: MIT License · Copyright (c) 2026 엄태원, 류승빈.",
                "MIT 라이선스는 저작권 및 허가 고지를 함께 포함하는 조건으로 앱의 이용, 복제, 수정, 배포를 허용합니다. 앱은 보증 없이 제공됩니다.",
                "포함된 Pretendard와 Wanted Sans 글꼴은 각각 SIL Open Font License 1.1을 따릅니다. 글꼴에는 앱의 MIT 라이선스가 적용되지 않습니다.",
            ],
            [],
            "앱과 글꼴의 라이선스 전문은 배포 폴더의 LICENSE와 Assets/Fonts 폴더에서 확인할 수 있습니다.",
            [
                new("MIT 라이선스 원문", "https://opensource.org/license/mit"),
                new("Pretendard 라이선스", "https://github.com/orioncactus/pretendard/blob/main/LICENSE"),
                new("Wanted Sans 라이선스", "https://github.com/wanteddev/wanted-sans/blob/main/OFL.txt"),
            ]),
    ];

    public HelpPage()
    {
        InitializeComponent();
        AppVersionText.Text = $"TIMETABLE AI v{AppDiagnostics.Version}";
        HelpTopicListView.ItemsSource = Topics;
        HelpTopicListView.SelectedIndex = 0;
        // The article is built in code, so its brushes have to be rebuilt on a theme switch.
        ActualThemeChanged += (_, _) => RenderSelectedTopic();
    }

    private void HelpTopicListView_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        RenderSelectedTopic();

    private async void ReplayTutorialButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.GetRequiredService<SchedulerAppContext>().Input.IsSolving)
            {
                await new ContentDialog
                {
                    XamlRoot = XamlRoot, Title = "자동 편성 중입니다",
                    Content = "편성이 끝난 뒤 사용법 안내를 다시 볼 수 있습니다.", CloseButtonText = "확인",
                }.ShowAsync();
                return;
            }
            if (TimetableScheduler.Tutorial.GuidedTour.FindShell(this) is { } shell)
                await shell.RunGuidedTourAsync();
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "사용법 안내 오류");
        }
    }

    private void RenderSelectedTopic()
    {
        if (HelpTopicListView.SelectedItem is not HelpTopic topic)
            return;

        HelpTopicTitleText.Text = topic.Title;
        HelpTopicBodyPanel.Children.Clear();

        foreach (var paragraph in topic.Paragraphs)
            HelpTopicBodyPanel.Children.Add(BodyText(paragraph));

        if (topic.Steps.Count > 0)
            HelpTopicBodyPanel.Children.Add(BuildSteps(topic.Steps));

        if (!string.IsNullOrWhiteSpace(topic.Closing))
            HelpTopicBodyPanel.Children.Add(BodyText(topic.Closing!));

        if (topic.Links is not null)
        {
            foreach (var link in topic.Links)
            {
                HelpTopicBodyPanel.Children.Add(new HyperlinkButton
                {
                    Content = link.Title,
                    NavigateUri = new Uri(link.Url),
                });
            }
        }
    }

    private TextBlock BodyText(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["BodyTextStyle"],
        Foreground = ThemeBrushesFor("InkSecondaryBrush"),
        TextWrapping = TextWrapping.WrapWholeWords,
    };

    private Brush? ThemeBrushesFor(string key) => ThemeBrushes.Get(this, key);

    private UIElement BuildSteps(IReadOnlyList<string> steps)
    {
        var host = new StackPanel { Spacing = 12 };
        for (var index = 0; index < steps.Count; index++)
        {
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var marker = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = AppRadii.Small,
                Background = ThemeBrushesFor("PrimaryButtonBackgroundBrush"),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = (index + 1).ToString(),
                    FontSize = UiScale.Font(13),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = ThemeBrushesFor("PrimaryButtonForegroundBrush"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            row.Children.Add(marker);

            var text = new TextBlock
            {
                Text = steps[index],
                Style = (Style)Application.Current.Resources["BodyTextStyle"],
                TextWrapping = TextWrapping.WrapWholeWords,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            host.Children.Add(row);
        }

        return new Border
        {
            Background = ThemeBrushesFor("SurfaceSubtleBrush"),
            CornerRadius = AppRadii.Card,
            Padding = new Thickness(20, 18, 20, 18),
            Child = host,
        };
    }

}

public sealed record HelpTopic(
    string Title,
    IReadOnlyList<string> Paragraphs,
    IReadOnlyList<string> Steps,
    string? Closing,
    IReadOnlyList<HelpLink>? Links = null);

public sealed record HelpLink(string Title, string Url);
