from pathlib import Path
import re
from docx import Document
from docx.shared import Pt
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

md_path = Path(__file__).resolve().parents[1] / "API_VERSIONING_EarnMate.md"
out_path = Path(__file__).resolve().parent / "API_VERSIONING_EarnMate.docx"

text = md_path.read_text(encoding="utf-8")
doc = Document()
style = doc.styles["Normal"]
style.font.name = "Calibri"
style.font.size = Pt(11)

INLINE_RE = re.compile(r"(\*\*[^*]+\*\*|`[^`]+`)")


def add_inline_runs(paragraph, content: str) -> None:
    for part in INLINE_RE.split(content):
        if not part:
            continue
        if part.startswith("**") and part.endswith("**"):
            run = paragraph.add_run(part[2:-2])
            run.bold = True
        elif part.startswith("`") and part.endswith("`"):
            run = paragraph.add_run(part[1:-1])
            run.font.name = "Consolas"
            run.font.size = Pt(9)
        else:
            paragraph.add_run(part)


def add_code_block(block_lines: list[str]) -> None:
    p = doc.add_paragraph()
    run = p.add_run("\n".join(block_lines))
    run.font.name = "Consolas"
    run.font.size = Pt(9)
    p.paragraph_format.space_before = Pt(4)
    p.paragraph_format.space_after = Pt(8)
    p_pr = p._p.get_or_add_pPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:fill"), "F5F5F5")
    p_pr.append(shd)


def flush_table(table_rows: list[str]) -> None:
    rows: list[list[str]] = []
    for row in table_rows:
        cells = [c.strip() for c in row.strip("|").split("|")]
        if all(re.match(r"^:?-+:?$", c.replace(" ", "")) for c in cells):
            continue
        rows.append(cells)
    if not rows:
        return
    cols = max(len(r) for r in rows)
    table = doc.add_table(rows=len(rows), cols=cols)
    table.style = "Table Grid"
    for r_idx, row in enumerate(rows):
        for c_idx in range(cols):
            val = row[c_idx] if c_idx < len(row) else ""
            cell = table.rows[r_idx].cells[c_idx]
            cell.text = ""
            p = cell.paragraphs[0]
            add_inline_runs(p, val)
            if r_idx == 0:
                for run in p.runs:
                    run.bold = True
    doc.add_paragraph()


lines = text.splitlines()
i = 0
in_code = False
code_lines: list[str] = []
table_rows: list[str] = []

while i < len(lines):
    line = lines[i]

    if line.startswith("```"):
        if in_code:
            add_code_block(code_lines)
            code_lines = []
            in_code = False
        else:
            if table_rows:
                flush_table(table_rows)
                table_rows = []
            in_code = True
        i += 1
        continue

    if in_code:
        code_lines.append(line)
        i += 1
        continue

    if line.strip().startswith("|"):
        table_rows.append(line)
        i += 1
        continue

    if table_rows:
        flush_table(table_rows)
        table_rows = []

    if line.startswith("# "):
        doc.add_heading(line[2:].strip(), level=1)
    elif line.startswith("## "):
        doc.add_heading(line[3:].strip(), level=2)
    elif line.startswith("### "):
        doc.add_heading(line[4:].strip(), level=3)
    elif line.startswith("#### "):
        doc.add_heading(line[5:].strip(), level=4)
    elif line.strip() == "---":
        pass
    elif line.startswith("> "):
        p = doc.add_paragraph()
        add_inline_runs(p, line[2:].strip())
        for run in p.runs:
            run.italic = True
    elif re.match(r"^[-*] ", line):
        p = doc.add_paragraph(style="List Bullet")
        add_inline_runs(p, line[2:].strip())
    elif re.match(r"^\d+\. ", line):
        p = doc.add_paragraph(style="List Number")
        add_inline_runs(p, re.sub(r"^\d+\. ", "", line).strip())
    elif line.strip() == "":
        pass
    else:
        p = doc.add_paragraph()
        add_inline_runs(p, line.strip())
    i += 1

if table_rows:
    flush_table(table_rows)
if in_code and code_lines:
    add_code_block(code_lines)

doc.save(out_path)
print(out_path)
print(out_path.stat().st_size)
