using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Data;

namespace TimetableScheduler.Dialogs;

/// <summary>
/// Five-step usage tutorial. It opens automatically once, after the example project has been added and the
/// school information dialog has closed, and it can be replayed from the help page. The screen and button
/// names below are the ones the app really shows.
/// </summary>
public sealed partial class TutorialDialog : ContentDialog
{
    private static readonly TutorialStep[] Steps =
    [
        new("예시 프로젝트와 저장 시간표 열어보기",
            [
                "처음 실행하면 ‘연습용 예시 (서울대 컴퓨터공학부 공개 명칭 참고)’ 프로젝트가 자동으로 추가됩니다. 서울대학교 컴퓨터공학부의 공개된 교수·과목 이름을 참고한 연습용 예시이며, 실제 개설·배정 시간표가 아닙니다.",
                "‘전체 프로젝트’에서 이 프로젝트를 선택하고 ‘프로젝트 열기’를 누르세요. 왼쪽 메뉴의 ‘전체 시간표’에서 ‘연습용 시간표 1’을 고르고 ‘조회하기’를 누르면 통합·학년별·교수별·강의실별 보기로 바꿔 볼 수 있습니다.",
            ],
            "전체 프로젝트 → 프로젝트 열기 → 전체 시간표 → 연습용 시간표 1 → 조회하기"),
        new("교수·교과목·강의실과 조건 확인하기",
            [
                "‘교과목 관리’에서 시수·블럭 구성·분반을, ‘교수 관리’에서 수업 불가 시간을, ‘강의실 관리’에서 정원과 유형을 확인합니다.",
                "‘편성 규칙 관리’와 ‘편성 정책’에서 자동 편성에 적용되는 규칙을 봅니다. 예시 프로젝트를 고쳐도 설치된 원본 예시 파일은 바뀌지 않습니다.",
            ],
            "교과목 관리 · 교수 관리 · 강의실 관리 · 편성 규칙 관리 · 편성 정책"),
        new("자동 편성으로 후보 생성·비교·저장하기",
            [
                "‘전체 시간표’에서 ‘＋ 새 시간표 생성’을 누르면 ‘시간표 준비’ 체크리스트가 열립니다. 모두 완료되면 ‘자동 편성 설정으로 이동’을 누르고 생성 후보 수와 제한 시간을 정한 뒤 ‘자동 편성 시작’을 누릅니다.",
                "후보 미리보기에서 ‹ › 로 후보를 넘겨 비교하고, 마음에 드는 후보를 ‘저장’합니다.",
            ],
            "전체 시간표 → ＋ 새 시간표 생성 → 자동 편성 설정으로 이동 → 자동 편성 시작"),
        new("수동 편집·최종 검증하기",
            [
                "저장한 시간표를 연 뒤 ‘수정하기’를 누르면 수동 편집 화면에서 수업 블럭을 옮길 수 있습니다. ‘검증 실행’으로 문제를 확인하고 ‘저장’합니다.",
                "시간표 조회 화면의 ‘최종 검증’에서 남은 오류를 확인하고, 오류가 없으면 ‘확정’합니다.",
            ],
            "시간표 조회 → 수정하기 / 최종 검증 → 확정"),
        new("Excel 출력과 프로젝트 백업하기",
            [
                "시간표 조회 화면의 ‘Excel 내보내기’로 .xlsx 파일을 저장합니다.",
                "‘전체 프로젝트’에서 프로젝트를 선택하고 ‘선택한 프로젝트 백업’을 누르면 .db 파일이 만들어집니다. 다른 PC의 ‘프로젝트 불러오기’로 이어서 작업할 수 있습니다.",
                "이 안내는 ‘도움말 및 지원’의 ‘사용법 안내 다시 보기’에서 언제든 다시 볼 수 있습니다.",
            ],
            "시간표 조회 → Excel 내보내기 · 전체 프로젝트 → 선택한 프로젝트 백업"),
    ];

    private int _index;
    private bool _completed;

    public TutorialDialog()
    {
        InitializeComponent();
        Render();
    }

    /// <summary>Shows the tutorial and records whether it was completed or skipped for this user.</summary>
    public static async Task RunAsync(XamlRoot xamlRoot)
    {
        var dialog = new TutorialDialog { XamlRoot = xamlRoot };
        await dialog.ShowAsync();
        App.GetRequiredService<SqliteRepository>().SaveTutorialState(dialog._completed
            ? FirstRunGuideStates.TutorialCompleted
            : FirstRunGuideStates.TutorialSkipped);
    }

    /// <summary>True once, for a new user whose example project is ready and who has not seen the tutorial.</summary>
    public static bool IsDue()
    {
        var guide = App.GetRequiredService<SqliteRepository>().LoadFirstRunGuide();
        return guide.ExampleProjectState == FirstRunGuideStates.ExampleDone && guide.TutorialState is null;
    }

    private void Dialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_index == Steps.Length - 1)
        {
            _completed = true;
            return;
        }
        args.Cancel = true;
        _index++;
        Render();
    }

    private void Dialog_SecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        if (_index == 0) return;
        _index--;
        Render();
    }

    private void Render()
    {
        var step = Steps[_index];
        StepCounterText.Text = $"{_index + 1} / {Steps.Length}단계";
        StepTitleText.Text = step.Title;
        StepBodyPanel.Children.Clear();
        foreach (var paragraph in step.Paragraphs)
            StepBodyPanel.Children.Add(new TextBlock
            {
                Text = paragraph,
                Style = (Style)Application.Current.Resources["BodyTextStyle"],
                TextWrapping = TextWrapping.WrapWholeWords,
            });
        StepWhereText.Text = "위치: " + step.Where;
        PrimaryButtonText = _index == Steps.Length - 1 ? "완료" : "다음";
        IsSecondaryButtonEnabled = _index > 0;
    }

    private sealed record TutorialStep(string Title, IReadOnlyList<string> Paragraphs, string Where);
}
