# Screen design audit report

## Method and limitation

The 23 PNG files in `docs/` were reviewed against the active WinUI XAML, shared styles and
route-specific controls. The current build started successfully, but the desktop capture connector
in this environment did not expose the app window, so this report records a static-layout review
rather than a misleading pixel-diff claim. A DPI-aware live recapture remains the final visual-QA
step for an environment where the window is available to the capture connector.

`RealTimetableGrid`, its lesson cards and timetable-internal toolbars are protected. They were not
changed or evaluated as implementation targets; only their containing page hierarchy is assessed.

## Critical reassessment

The earlier verdicts below overstated visual parity: shared tokens and common cards were treated as
proof of hierarchy. They are not. The application still had static journey text, equal-weight cards,
metric strips that displaced the main decision, dense default filters, raw codes in list rows, and
semantic-color leakage. This follow-up corrects the most consequential instances without changing
the protected timetable interior.

- `ActionGuide` now updates when the selected project, readiness state, generation state, candidate,
  or validation result changes; it no longer only renders a fixed sentence after `Loaded`.
- Project, readiness, generation, candidate comparison, and validation now state the current
  decision and its reason. Readiness removes the five non-decision identity tiles; generation keeps
  only time remaining and generated candidates.
- Candidate and validation filters default to essential choices, with secondary controls collapsed.
  Candidate rows and validation rows no longer lead with opaque internal codes or mixed-language
  `Hard` wording.
- Recent activity uses neutral metadata color, destructive actions use the common danger button,
  and repeated literal list spacing is replaced by the shared spacing scale where touched.

## Reference-screen results

| Reference | Result | Remaining visual work | Timetable interior |
| --- | --- | --- | --- |
| 전체프로젝트 | Needs live review | Dynamic selection guidance is now present; the right preview still needs live-density review. | N/A |
| 새프로젝트만들기 | Similar | Method cards and basic-info flow remain functionally richer than the mockup. | N/A |
| 프로젝트준비현황 | Needs live review | The checklist and remaining work now lead; identity tiles were removed. | N/A |
| 교과목관리 | Similar | Table plus inspector follows the target hierarchy; live-check column density. | N/A |
| 교수관리 | Similar | List, inspector and availability editor match the two-pane intent. | N/A |
| 강의실관리 | Similar | List and detail editor match the target hierarchy. | N/A |
| 편성규칙관리 | Similar | Rule list and details use the same split-pane pattern. | N/A |
| 교과목-Excel데이터가져오기 | Similar | Upload, preview and confirmation preserve the target progression. | N/A |
| 준비상태및오류해결 | Similar | Issue list and resolution panel follow the target structure. | N/A |
| 자동편성설정 | Similar | Settings and supporting inspector align; live-check dense controls. | N/A |
| 자동편성진행-후보미리보기 | Needs live review | Progress and candidate decision hierarchy was reduced; protected timetable interior remains untouched. | Protected |
| 전체시간표 | Similar | List and external preview framing align. | Protected |
| 시간표조회 | Similar | Header and result summary align. | Protected |
| 수동편집-충돌내역 | Similar | Outer editor tools and conflict panel align. | Protected |
| 최종검증및확정 | Needs live review | Blocking-error guidance and collapsed secondary filters reduce default density. | N/A |
| 수동편집-Excel내보내기 | Similar | Export options and non-live preview use the intended hierarchy. | Protected |
| 변경이력 | Near match | Filter strip and history table match the reference. | N/A |
| 앱설정-간략 / 앱설정-상세 | Near match | Sectioned settings rows are consistent with both supplied variants. | N/A |
| 백업복원-복원확인대화상자 | Similar | Dialog remains a destructive-action confirmation with separate cancel action. | N/A |
| 도움말-자동편성기능활용 / 도움말-자동편성가이드 | Similar | Topic navigation and article panel use the target layout. | N/A |
| 편성정책 | Similar | Policy form is consistent with the supplied form-card composition. | N/A |

## Auxiliary routes without a reference image

Project information, semester settings, onboarding, automatic-scheduling failure and candidate
comparison use the same page header, card weights, form fields, metrics, button hierarchy and
responsive stacking as the reviewed screens. They require no route-specific visual change in this
pass.

## Completed correction

The shared `PageHeader` purpose description remains supplemental; it is not considered a complete
journey solution. The state-aware guide supplies the decision context on high-impact routes without
changing workflow, data values, navigation behavior, timetable grid, lesson cards, or timetable
toolbar.

## Final live-QA checklist

- Re-capture each reference route at a DPI-aware wide desktop size where the desktop capture
  connector can bind to the app window.
- Recheck the main routes at normal and compact widths for clipped primary actions.
- Exercise project selection, input save, readiness-issue navigation, candidate selection, manual
  editing, validation, export and backup/restore entry points after the visual changes.

## Build and regression result

- `dotnet build TimetableScheduler\\TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore`:
  passed with zero warnings and zero errors.
- `dotnet test tests\\TimetableScheduler.Data.Tests\\TimetableScheduler.Data.Tests.csproj --no-restore`:
  192 passed and 2 failed. The failures pre-date this correction and concern the default timetable
  name and the automatic-scheduling manual-Cross layout contract.
- `dotnet test wpf\\TimetableScheduler.Wpf.Tests\\TimetableScheduler.Wpf.Tests.csproj --no-restore`:
  59 passed and 1 failed. The failure is the pre-existing WPF timetable-grid chip render test.

## Follow-up: general-menu journey guidance

The first audit found that the creation workflow had explicit steps while general menus did not
always state the next useful action. `ActionGuide` now appears directly below the header on the
project list, course, professor, room, rule, change-history, app-settings, help and backup/restore
screens. Each guide points only to an existing action on that screen; it adds no command, synthetic
status, data or workflow.

The protected timetable routes (saved list, viewer, candidate preview, manual edit and export) do
not use this control, so their grid, lesson-card and internal-toolbar designs remain untouched.

After this follow-up, the x64 WinUI build still passed with zero warnings and zero errors. The data
test baseline remains 192/194; its two documented failures concern an older timetable-name
expectation and a removed manual-Cross layout contract. The WPF suite is 59/60 after updating the
sidebar spacing contract to the shared token; its remaining failure is the existing timetable-grid
chip render test.
