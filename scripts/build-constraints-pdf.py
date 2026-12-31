"""Create the contact-facing constraints handout, without implementation/review material."""
from pathlib import Path
import argparse

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle, PageBreak


ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("--version", default="1.2.5")
parser.add_argument("--output", type=Path, default=ROOT / "output/pdf/TIMETABLE_AI_제약조건_안내.pdf")
args = parser.parse_args()
args.output.parent.mkdir(parents=True, exist_ok=True)

pdfmetrics.registerFont(TTFont("Malgun", "C:/Windows/Fonts/malgun.ttf"))
pdfmetrics.registerFont(TTFont("MalgunBold", "C:/Windows/Fonts/malgunbd.ttf"))
pdfmetrics.registerFontFamily("Malgun", normal="Malgun", bold="MalgunBold")
INK = colors.HexColor("#172B35")
ACCENT = colors.HexColor("#286457")
PALE = colors.HexColor("#EEF4F1")
LINE = colors.HexColor("#D7E0DC")
styles = {
    "body": ParagraphStyle("body", fontName="Malgun", fontSize=10, leading=16, textColor=INK, wordWrap="CJK"),
    "cell": ParagraphStyle("cell", fontName="Malgun", fontSize=9.2, leading=14.6, textColor=INK, wordWrap="CJK"),
    "head": ParagraphStyle("head", fontName="MalgunBold", fontSize=9.2, leading=14.6, textColor=INK, wordWrap="CJK"),
    "title": ParagraphStyle("title", fontName="MalgunBold", fontSize=22, leading=30, textColor=INK, spaceAfter=9),
    "section": ParagraphStyle("section", fontName="MalgunBold", fontSize=13, leading=21, textColor=ACCENT, spaceBefore=13, spaceAfter=7),
    "note": ParagraphStyle("note", fontName="Malgun", fontSize=9, leading=14, textColor=INK, wordWrap="CJK", spaceBefore=7),
}


def p(text, style="body"):
    return Paragraph(text, styles[style])


def table(headers, rows, widths):
    content = [[p(text, "head") for text in headers]]
    content.extend([[p(text, "cell") for text in row] for row in rows])
    result = Table(content, colWidths=[width * mm for width in widths], repeatRows=1, hAlign="LEFT")
    result.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), PALE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 9),
        ("RIGHTPADDING", (0, 0), (-1, -1), 9),
        ("TOPPADDING", (0, 0), (-1, -1), 5),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
        ("LINEBELOW", (0, 0), (-1, 0), 0.8, ACCENT),
        ("LINEBELOW", (0, 1), (-1, -1), 0.35, LINE),
    ]))
    return result


def heading(number, title):
    return [p(f"{number}. {title}", "title"), Spacer(1, 5 * mm)]


def page_frame(canvas, document):
    canvas.saveState()
    canvas.setFont("Malgun", 8)
    canvas.setFillColor(ACCENT)
    canvas.drawString(18 * mm, A4[1] - 13 * mm, "TIMETABLE AI  |  시간표 자동 편성 제약조건")
    canvas.setFillColor(colors.HexColor("#65746F"))
    canvas.drawRightString(A4[0] - 18 * mm, A4[1] - 13 * mm, f"적용 버전 {args.version}")
    canvas.setStrokeColor(LINE)
    canvas.line(18 * mm, 15 * mm, A4[0] - 18 * mm, 15 * mm)
    canvas.drawString(18 * mm, 10 * mm, "필수 제약은 반드시 충족하고, 선호 조건은 가능한 범위에서 반영합니다.")
    canvas.drawRightString(A4[0] - 18 * mm, 10 * mm, str(document.page))
    canvas.restoreState()


story = heading(1, "기본 시간과 수업 구성")
story += [table(["항목", "제약 내용"], [
    ("수업 요일", "월요일부터 금요일까지 주 5일입니다."),
    ("수업 교시", "1~13교시입니다. 1교시는 09:00~10:00, 13교시는 21:00~22:00입니다."),
    ("학부 시간대", "학부 수업은 1~9교시에 배치합니다. 기본 학년은 1~4학년입니다."),
    ("대학원 시간대", "기본은 10~13교시입니다. 야간 수용량이 부족할 때만 정해진 한도 안에서 주간 배치를 허용합니다."),
    ("점심 시간", "고려 안 함, 4교시, 5교시, 요일별 4·5교시 중 하나를 선택합니다. 기본은 5교시입니다. 요일별 점심은 그날 모든 수업에 공통으로 적용합니다."),
], [35, 139]), p("주당 시수와 수업 묶음", "section"), table(["주당 시수", "허용하는 수업 구성"], [
    ("1시간", "1"), ("2시간", "2"), ("3시간", "1+2 또는 3"),
    ("4시간", "2+2 또는 4"), ("5시간", "1+2+2 또는 2+3"),
    ("6시간 이상", "전체를 한 묶음으로 표시하며, 실제 허용 시간대에 연속 배치할 수 있어야 함"),
], [35, 139]), p("묶음은 한 번에 이어서 진행하는 수업 덩어리입니다. 합계는 주당 시수와 같아야 합니다. 입력 순서는 의미가 같으므로 <b>1+2와 2+1은 같은 구성</b>으로 처리합니다. 여러 묶음은 서로 다른 요일에 배치합니다. 시간 고정 수업은 지정한 시간을 따릅니다.", "note"),
    p("2시간 수업의 시작 교시", "section"), table(["시간대·점심 설정", "가능한 시작 교시"], [
        ("학부 · 점심 고려 안 함", "1, 2, 3, 4, 5, 6, 7, 8"),
        ("학부 · 4교시 점심", "1, 2, 5, 6, 7, 8"),
        ("학부 · 5교시 점심", "1, 2, 3, 6, 7, 8"),
        ("대학원 · 기본 야간", "10, 11, 12"),
    ], [66, 108]), p("허용 시간대에서 점심을 제외한 연속 2교시에 배치합니다. 9·10교시를 이어 쓰는 2시간 수업은 허용하지 않습니다.", "note")]

story += [PageBreak()] + heading(2, "필수 제약: 사람·강의실·수업 시간")
story += [table(["조건", "반드시 지킬 내용"], [
    ("강의실 중복 금지", "같은 요일·교시에 한 강의실을 서로 다른 수업이 함께 사용할 수 없습니다."),
    ("교수 중복 금지", "주 담당 교수와 팀티칭 교수 모두 같은 시간에 서로 다른 수업을 맡을 수 없습니다."),
    ("교수 불가 시간", "담당 교수 중 한 명이라도 불가능한 시간에는 해당 수업을 배치할 수 없습니다. 비활성 교수는 새 편성 대상에서 제외합니다."),
    ("강의실 불가 시간", "강의실별 월~금 1~13교시의 불가 시간에는 수업을 배치할 수 없습니다."),
    ("주당 시수 충족", "과목별 주당 시수만큼 정확히 배치합니다. 여러 강의실을 동시에 사용해도 수업 시간은 한 번으로 계산합니다."),
    ("수강 인원과 정원", "일반 배치는 강의실 한 곳의 정원이 수강 인원 이상이어야 합니다. 여러 고정 강의실을 함께 쓰면 정원 합계를 비교합니다."),
    ("연속 수업", "시간 비고정 수업의 한 묶음은 정해진 길이만큼 연속 교시에 배치하고, 같은 강의실 구성으로 진행합니다."),
    ("같은 과목 분반 중복", "같은 과목의 서로 다른 분반끼리는 수업 시간을 겹칠 수 없습니다."),
    ("같은 학년 중복", "같은 학년의 서로 다른 과목은 시간을 겹칠 수 없습니다. 지정된 크로스 묶음은 예외이며, 교수·강의실 중복까지 허용하는 것은 아닙니다."),
    ("점심 시간 비우기", "선택한 점심 교시에는 수업을 배치하지 않습니다. 요일별 선택이면 그날 4·5교시 중 하나를 비웁니다."),
    ("고정 시간", "시간을 고정한 과목은 지정한 요일·교시에 배치합니다. 시간 고정과 강의실 지정은 별개입니다."),
    ("고정·불가 강의실", "지정한 고정 강의실 밖에는 배치할 수 없고, 불가 강의실도 사용할 수 없습니다. 고정 강의실 여러 개는 동시에 사용합니다. 실습실 또는 일반 강의실 제외를 선택하면 해당 종류의 강의실을 사용할 수 없습니다."),
], [43, 131]), p("팀티칭은 한 과목을 교수 여러 명이 함께 맡는 경우입니다. 수강 인원이나 강의실 정원이 비어 있거나 정원 0으로 입력되면 정원 비교를 충분히 할 수 없으므로 실제 값을 입력해야 합니다.", "note")]

story += [PageBreak()] + heading(3, "필수 제약: 분반·연계·시간대")
story += [table(["조건", "반드시 지킬 내용"], [
    ("두 분반 연달아 배치", "같은 교수 구성의 정확히 2개 분반이 같은 수업 구성을 가지면, 대응하는 묶음을 같은 날 앞뒤로 붙입니다. 시간 고정 분반·3시간 묶음은 제외하며, 가능한 인접 조합이 없는 경우에는 추가하지 않습니다."),
    ("자동 크로스", "지정한 과목의 대응 분반을 같은 시간에 엽니다. 2과목·각 2분반이면 A과목 1분반과 B과목 2분반, A과목 2분반과 B과목 1분반이 짝입니다. 시수·분반·수업 구성이 맞아야 합니다."),
    ("재수강생 고려", "옵션을 켜면 재수강 과목의 분반 중 최소 하나는 현재 학년의 다른 전공필수 수업 전체와 겹치지 않게 확보합니다. 모든 분반이 충돌 없이 열려야 한다는 뜻은 아닙니다."),
    ("크로스의 1시간 묶음", "크로스에 속한 과목이 2개 분반이고 수업 구성이 같으면, 대응하는 1시간 묶음은 같은 날 짝지은 인접 교시에 놓습니다. 시간 고정 분반은 제외합니다."),
    ("묶음별 다른 요일", "시간이 고정되지 않은 한 과목의 여러 수업 묶음은 서로 다른 요일에 배치합니다."),
    ("과목별 강의실 통일", "같은 과목의 모든 분반·요일에 한 강의실을 사용합니다. 해당 과목의 분반 중 하나라도 고정 강의실이 있으면 이 추가 통일 조건은 적용하지 않습니다."),
    ("학부·대학원 시간대", "학부는 주간, 대학원은 기본 야간으로 배치합니다. 대학원 과목은 주당 4시간을 초과할 수 없습니다."),
    ("학교·학년 공통 시간", "학교 전체 또는 지정 학년의 공통 고정 시간에는 대상 학년의 시간 비고정 수업을 놓지 않습니다. 개별 시간 고정 수업은 차단 대상에서 제외합니다."),
], [43, 131]), p("대학원 주간 배치 예외의 한도", "section"),
    p("야간 기본 수용량은 <b>5일 × 4교시 = 주 20칸</b>입니다. 필요한 야간 수업 칸이 20칸을 초과하는 양과, 3시간 묶음이 5개를 초과하는 경우의 초과 묶음 수 × 3 중 큰 값을 주간 허용 한도로 사용합니다. 크로스로 함께 열리는 과목은 수용량 계산에서 조정하며, 대학원 크로스가 있으면 3시간 묶음 수에 따른 보정은 적용하지 않습니다.", "note"),
    p("주간 예외가 생겨도 무제한 주간 배치는 허용하지 않습니다. 대학원 주간 수업 시간의 합은 계산된 한도 이하여야 합니다.", "note")]

story += [PageBreak()] + heading(4, "선호 조건")
story += [p("필수 제약을 만족하는 시간표 중에서 더 나은 배치를 고르는 기준입니다. 선호를 충족하기 어려워도 그 자체가 기본적인 배치 금지 조건은 아닙니다. 편성 규칙 관리에서 선택한 선호만 아래 순서로 반영합니다."), Spacer(1, 7 * mm),
    table(["선호", "반영 내용"], [
        ("특정 시간 회피", "월요일 1~4교시와 금요일 6~9교시 수업을 줄입니다. 교수 선호·기피 시간이 등록되어 있으면 함께 반영합니다."),
        ("교수 출강 요일 집중", "시간 비고정 담당 수업이 2개 이상인 교수의 출강 요일을 주 3일 이내로 모으도록 합니다. 이 기준은 주 담당 교수를 대상으로 하며 팀티칭 추가 교수와 시간 고정 수업은 집계에서 제외합니다."),
        ("묶음 사이 요일 간격", "시간 비고정 과목의 여러 수업 묶음은 요일 차이 2일을 가장 선호합니다. 예를 들어 월·수 또는 화·목입니다. 요일 차이 1일보다 2일을 우선하며, 3일 이상 떨어진 배치의 선호는 낮습니다."),
        ("1교시 부담 분산", "교수별 1교시 수업이 주 2일을 넘지 않도록 분산합니다. 주 담당·팀티칭 교수를 모두 포함하고 시간 고정 수업은 제외합니다."),
    ], [43, 131]), p("선호의 수치 기준", "section"),
    table(["기준", "적용 값"], [
        ("출강 요일", "주 3일을 넘는 양을 줄임. 해당 선호에서 찾은 수준보다 추가 초과량 1까지 허용"),
        ("수업 간 요일 차이", "2일: 벌점 0 / 1일: 벌점 1 / 같은 날 또는 3일 이상: 벌점 4. 같은 날 배치는 필수 제약으로 별도 금지"),
        ("1교시", "교수별 주 2일을 넘는 양을 줄임"),
    ], [43, 131]), p("필수 제약과 선호 조건이 충돌하면 필수 제약을 우선합니다. 시간 제한과 입력 조건에 따라 모든 선호를 동시에 만족하는 시간표가 없을 수 있습니다.", "note")]

document = SimpleDocTemplate(str(args.output), pagesize=A4, leftMargin=18 * mm, rightMargin=18 * mm,
                             topMargin=23 * mm, bottomMargin=21 * mm,
                             title="TIMETABLE AI 시간표 자동 편성 제약조건", author="TIMETABLE AI")
document.build(story, onFirstPage=page_frame, onLaterPages=page_frame)
print(args.output)
