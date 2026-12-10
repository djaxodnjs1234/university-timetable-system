# 224 Guided tour overlay (replaces the 5-step tutorial dialog)

Owner feedback (2026-12-10): the tutorial dialog has too much text. Wanted: a web-style product tour that
walks through the practice example's real screens, moves smoothly between steps, dims everything except the
highlighted part, draws a box around it and explains it in at most two lines.

## Steps

1. Add `Tutorial/GuidedTourOverlay` (UserControl hosted on top of `ShellPage`, spans sidebar + content).
   - Dim layer = `Path` with an even-odd hole; highlight ring; callout card (counter, title, ≤2-line body,
     건너뛰기 / 이전 / 다음·완료). The overlay swallows clicks so the tour stays deterministic.
   - Hole, ring and card move together with a per-frame ease-out tween (~380 ms); card text fades in.
   - Esc = skip, ←/→ and Enter = previous/next. Recomputes on window resize.
   - Verify: build; screenshots at 1280×860 and 640×600 show hole on target and card inside the window.
2. Add `Tutorial/GuidedTour` step list. Each step prepares its screen (navigate / select / press a view
   button) and resolves its target by `x:Name`; a missing target shows the card centred with no hole.
   Steps: example project → saved timetables → 새 시간표 생성 → timetable grid → 교수별 view (switches live)
   → 수정하기·최종 검증 → Excel 내보내기 → sidebar data menus → 도움말 (replay).
   - Verify: real app run on an isolated data dir walks all steps forward and back.
3. Wire it: `MainWindow` starts the tour after the school dialog when `IsDue()`; Help page replay starts it
   (refused with a message while auto scheduling runs). State is saved as before (COMPLETED / SKIPPED).
   Delete `Dialogs/TutorialDialog`.
   - Verify: first run shows tour once; restart does not; Help replay works; tests pass.
4. Docs: user-guide, install-guide, README, data.md, manual text + tutorial screenshot.
   - Verify: no doc mentions the old "5단계" dialog.

## Progress log

- Steps 1–3 done. `Tutorial/GuidedTourOverlay` + `Tutorial/GuidedTour` (9 steps); `TutorialDialog` deleted.
  Per-frame tracking follows late layout; WinUI `RectangleGeometry` has no radius, so the hole is a
  `PathGeometry` built in code. Card falls back to the roomiest side when no side fits (125% scaling).
- Verified (Debug, isolated data dirs, UIA scripts in the session scratchpad): all 9 steps forward, 5→4→5 back,
  완료 at 1280×860 and 640×600, card inside the window every step; restart does not show it again; Help replay
  opens it and 건너뛰기 closes it; DB `TutorialState` written. Tests 359/359.
- Not verified: keyboard (Esc/←/→) — SendKeys is denied on this locked session.
- Step 4 done. Docs updated; manual shot `02-tutorial.png` replaced with tour step 5; PDF rebuilt (6 pages).
- Found while doing it: `03-projects.png` (in v1.2.0, commit 6e94eac, and the v1.2.0 Setup's PDF) showed this
  PC's real school name in the sidebar (imported from a legacy `school-onboarding.json`). Masked in the image;
  history/release still contain the old image — owner decision.
- Owner (2026-12-10): school name in screenshots is fine; ship as a new version (1.2.1), not a history rewrite.
- Same release, owner requests: example seed drops 부트캠프 (base 25) and ROTC3/ROTC4 (bases 28–31); project
  renamed `연습용 예시`. `--create`/`--verify` pass (33 sections, 3 saved timetables valid). Manual shots
  recaptured at a fixed 1400×900 (the capture script now restores the window size before each shot).
- `build-manual.ps1` ignored Edge's stderr diagnostics: they aborted `publish-release.ps1` when its output was
  redirected. It also deletes the old PDF first so the existence check is meaningful.
- Verified: `publish-release.ps1` (tests 359/359, example verified, Setup built); 1.2.0 → 1.2.1 silent upgrade
  keeps one uninstall entry and the DB, app starts; uninstall keeps the DB. Existing 1.2.0 users keep their
  old example (provisioned once by design).
