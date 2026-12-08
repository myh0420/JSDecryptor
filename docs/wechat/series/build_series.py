from __future__ import annotations

import html
import re
from pathlib import Path
from string import Template

ROOT = Path(__file__).resolve().parent

ARTICLES = [
    {
        "source": "01-去混淆不是一键按钮.md",
        "output": "01-去混淆不是一键按钮.html",
        "header": "assets/series-01.png",
        "index": 1,
        "read": "约 6 分钟",
        "next_title": "先让脚本变回文本：解密、解压和失败时的退路",
    },
    {
        "source": "02-先让脚本变回文本.md",
        "output": "02-先让脚本变回文本.html",
        "header": "assets/series-02.png",
        "index": 2,
        "read": "约 7 分钟",
        "next_title": "删之前，先证明能删：AST 反混淆的保守边界",
    },
    {
        "source": "03-删之前先证明能删.md",
        "output": "03-删之前先证明能删.html",
        "header": "assets/series-03.png",
        "index": 3,
        "read": "约 8 分钟",
        "next_title": "把工具放进真实流程：门面、批量、安全与 162 个用例",
    },
    {
        "source": "04-把工具放进真实流程.md",
        "output": "04-把工具放进真实流程.html",
        "header": "assets/series-04.png",
        "index": 4,
        "read": "约 8 分钟",
        "next_title": "",
    },
]

CODE_STYLE = (
    "padding:1px 5px;border-radius:3px;background:#f1f5f8;color:#0e7490;"
    "font-family:Consolas,monospace;font-size:14px;"
)
P_STYLE = "margin:16px 20px 0;font-size:16px;line-height:1.95;color:#34424e;text-align:justify;"
H2_STYLE = "margin:34px 20px 0;font-size:21px;line-height:1.6;color:#10202b;font-weight:bold;"
H3_STYLE = "margin:24px 20px 0;font-size:17px;line-height:1.7;color:#10202b;font-weight:bold;"


def inline(text: str) -> str:
    text = html.escape(text, quote=False)
    text = re.sub(r"\*\*(.+?)\*\*", r'<strong style="color:#10202b;">\1</strong>', text)
    text = re.sub(
        r"`([^`]+)`",
        lambda m: f'<span style="{CODE_STYLE}">{m.group(1)}</span>',
        text,
    )
    text = re.sub(
        r"\[([^\]]+)\]\(([^)]+)\)",
        r'<a href="\2" style="color:#0e7490;text-decoration:none;border-bottom:1px solid #b9e3ea;">\1</a>',
        text,
    )
    return text


def render_code(lines: list[str]) -> str:
    out: list[str] = []
    for line in lines:
        escaped = html.escape(line, quote=False).replace(" ", "&nbsp;")
        out.append(escaped if escaped else "&nbsp;")
    return (
        '<section style="margin:18px 20px 0;padding:16px;background:#0b1623;border-radius:8px;">\n'
        '<p style="margin:0;font-family:Consolas,monospace;font-size:13px;line-height:1.85;'
        'color:#d7e7f3;word-break:break-all;">' + "<br>".join(out) + "</p>\n</section>"
    )


def is_block_start(line: str) -> bool:
    return bool(
        re.match(r"^(##|###|!\[|- |\d+\. |> |---$|```)", line)
    )


def render_blocks(body: str) -> str:
    lines = body.replace("\r\n", "\n").split("\n")
    out: list[str] = []
    i = 0
    while i < len(lines):
        line = lines[i]

        if not line.strip():
            i += 1
            continue

        if line.startswith("```"):
            i += 1
            code: list[str] = []
            while i < len(lines) and not lines[i].startswith("```"):
                code.append(lines[i])
                i += 1
            i += 1
            out.append(render_code(code))
            continue

        image = re.match(r"^!\[(.*?)\]\((.*?)\)$", line)
        if image:
            alt, src = image.group(1), image.group(2)
            out.append(
                f'<img src="{src}" alt="{html.escape(alt, quote=True)}" '
                'style="display:block;width:100%;height:auto;margin:24px 0 0;">'
            )
            i += 1
            if i < len(lines) and lines[i].startswith("^ "):
                out.append(
                    '<p style="margin:8px 20px 0;font-size:12px;line-height:1.6;color:#8b9aa7;'
                    'text-align:center;">' + inline(lines[i][2:]) + "</p>"
                )
                i += 1
            continue

        heading = re.match(r"^##\s+(.*)$", line)
        if heading:
            value = heading.group(1).strip()
            numbered = re.match(r"^(\d{2})\s+(.*)$", value)
            if numbered:
                number, title = numbered.group(1), numbered.group(2)
                content = (
                    f'<span style="color:#0e7490;font-family:Consolas,monospace;'
                    f'font-size:16px;">{number}</span>　{inline(title)}'
                )
            else:
                content = inline(value)
            out.append(f'<p style="{H2_STYLE}">{content}</p>')
            out.append('<section style="width:38px;height:3px;background:#22b8cf;margin:9px 20px 0;"></section>')
            i += 1
            continue

        subheading = re.match(r"^###\s+(.*)$", line)
        if subheading:
            out.append(f'<p style="{H3_STYLE}">{inline(subheading.group(1).strip())}</p>')
            i += 1
            continue

        if line.startswith("- "):
            items: list[str] = []
            while i < len(lines) and lines[i].startswith("- "):
                items.append(lines[i][2:].strip())
                i += 1
            out.append('<section style="margin:18px 20px 0;padding-left:14px;border-left:2px solid #d8ecef;">')
            for idx, item in enumerate(items):
                margin = "0" if idx == 0 else "10px 0 0"
                out.append(
                    f'<p style="margin:{margin};font-size:15px;line-height:1.85;color:#34424e;">'
                    f'<span style="color:#0e7490;">•</span>　{inline(item)}</p>'
                )
            out.append("</section>")
            continue

        ordered = re.match(r"^(\d+)\.\s+(.*)$", line)
        if ordered:
            items = []
            while i < len(lines):
                m = re.match(r"^(\d+)\.\s+(.*)$", lines[i])
                if not m:
                    break
                items.append(m.group(2).strip())
                i += 1
            out.append('<section style="margin:18px 20px 0;padding-left:14px;border-left:2px solid #d8ecef;">')
            for idx, item in enumerate(items, start=1):
                margin = "0" if idx == 1 else "10px 0 0"
                out.append(
                    f'<p style="margin:{margin};font-size:15px;line-height:1.85;color:#34424e;">'
                    f'<span style="display:inline-block;width:20px;height:20px;line-height:20px;'
                    f'text-align:center;border-radius:50%;background:#e6f9fb;color:#0e7490;'
                    f'font-size:11px;font-family:Consolas,monospace;vertical-align:1px;">{idx}</span>'
                    f'　{inline(item)}</p>'
                )
            out.append("</section>")
            continue

        if line.startswith("> "):
            quote: list[str] = []
            while i < len(lines) and lines[i].startswith("> "):
                quote.append(lines[i][2:].strip())
                i += 1
            out.append(
                '<section style="margin:18px 20px 0;padding:14px 16px;background:#f2fbfd;'
                'border-left:3px solid #22b8cf;">'
            )
            for idx, item in enumerate(quote):
                margin = "0" if idx == 0 else "8px 0 0"
                out.append(
                    f'<p style="margin:{margin};font-size:15px;line-height:1.9;color:#38515f;">'
                    f"{inline(item)}</p>"
                )
            out.append("</section>")
            i += 1
            continue

        if line.strip() == "---":
            out.append('<section style="margin:28px 20px 0;border-top:1px solid #e6edf1;font-size:0;line-height:0;">&nbsp;</section>')
            i += 1
            continue

        para: list[str] = [line.strip()]
        i += 1
        while i < len(lines) and lines[i].strip() and not is_block_start(lines[i]):
            para.append(lines[i].strip())
            i += 1
        out.append(f'<p style="{P_STYLE}">{inline(" ".join(para))}</p>')

    return "\n\n  ".join(out)


HTML_TEMPLATE = Template("""<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>$title｜JSDecryptor 设计笔记</title>
</head>
<body style="margin:0;padding:0;background:#e9eef2;">

<div style="position:fixed;top:12px;right:12px;z-index:9999;">
  <button onclick="copyArticle();return false;" style="display:block;padding:10px 15px;border:0;border-radius:7px;background:#0e7490;color:#ffffff;font-size:14px;font-family:'Microsoft YaHei',sans-serif;box-shadow:0 4px 14px rgba(0,0,0,.18);cursor:pointer;">复制正文</button>
</div>

<div id="article" style="max-width:677px;margin:0 auto;background:#ffffff;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI','Microsoft YaHei',sans-serif;color:#2b3742;">

  <img src="$header" alt="$title" style="display:block;width:100%;height:auto;margin:0;">

  <p style="margin:26px 20px 0;font-size:12px;line-height:1.6;color:#0e7490;letter-spacing:1.5px;">$kicker</p>

  <p style="margin:12px 20px 0;font-size:28px;line-height:1.45;color:#111c26;font-weight:bold;letter-spacing:-0.3px;">$title</p>

  <p style="margin:14px 20px 0;font-size:17px;line-height:1.75;color:#526472;">$subtitle</p>

  <p style="margin:20px 20px 0;padding:13px 0;border-top:1px solid #edf1f4;border-bottom:1px solid #edf1f4;font-size:12px;line-height:1.6;color:#8796a3;letter-spacing:0.5px;">JSDecryptor 设计笔记　|　$read　|　系列 $index / 4</p>

  $content

  <section style="margin:30px 20px 0;padding:16px 18px;background:#f7fafb;border:1px solid #e6edf1;border-radius:8px;">
    <p style="margin:0;font-size:12px;line-height:1.6;color:#0e7490;letter-spacing:1px;">JSDECRYPTOR 设计笔记 · 系列 $index / 4</p>
    <p style="margin:7px 0 0;font-size:15px;line-height:1.8;color:#34424e;">$next_line</p>
  </section>

  <p style="margin:24px 20px 0;font-size:14px;line-height:1.9;color:#607583;">项目地址：<br><span style="color:#0e7490;">https://github.com/myh0420/JSDecryptor</span></p>

  <p style="margin:24px 20px 0;font-size:11px;line-height:1.7;color:#9aa8b2;text-align:center;">本文为项目设计笔记，仅用于授权范围内的代码分析与安全研究。</p>

  <img src="../assets/07-follow.png" alt="关注我，继续拆下一层" style="display:block;width:100%;height:auto;margin:30px 0 0;">

  <section style="height:32px;font-size:0;line-height:0;">&nbsp;</section>

</div>

<div id="toast" style="display:none;position:fixed;left:50%;bottom:28px;transform:translateX(-50%);z-index:10000;padding:10px 16px;border-radius:6px;background:rgba(7,17,31,.92);color:#d9f6ff;font-size:13px;font-family:'Microsoft YaHei',sans-serif;">已复制正文，去公众号编辑器粘贴</div>

<script>
function copyArticle() {
  var el = document.getElementById('article');
  var selection = window.getSelection();
  var range = document.createRange();
  range.selectNodeContents(el);
  selection.removeAllRanges();
  selection.addRange(range);

  var ok = false;
  try {
    ok = document.execCommand('copy');
  } catch (e) {
    ok = false;
  }

  selection.removeAllRanges();
  var toast = document.getElementById('toast');
  toast.innerHTML = ok ? '已复制正文，去公众号编辑器粘贴' : '复制失败，请手动全选正文';
  toast.style.display = 'block';
  window.setTimeout(function () { toast.style.display = 'none'; }, 2400);
}
</script>

</body>
</html>
""")


def parse_front_matter(text: str) -> tuple[dict[str, str], str]:
    match = re.match(r"^---\n(.*?)\n---\n", text, re.S)
    if not match:
        raise ValueError("缺少 front matter")
    meta: dict[str, str] = {}
    for line in match.group(1).splitlines():
        if not line.strip():
            continue
        key, value = line.split(":", 1)
        meta[key.strip()] = value.strip()
    return meta, text[match.end():]


def build_article(spec: dict) -> None:
    source = ROOT / spec["source"]
    meta, body = parse_front_matter(source.read_text(encoding="utf-8"))
    content = render_blocks(body)

    index = spec["index"]
    if spec["next_title"]:
        next_line = f'下一篇：{spec["next_title"]}'
    else:
        next_line = "系列到此结束。四篇连起来，就是一条从密文到可维护代码的完整路径。"

    html_text = HTML_TEMPLATE.substitute(
        title=html.escape(meta["title"], quote=False),
        subtitle=html.escape(meta["subtitle"], quote=False),
        kicker=html.escape(meta["kicker"], quote=False),
        read=html.escape(meta["read"], quote=False),
        header=spec["header"],
        index=index,
        content=content,
        next_line=html.escape(next_line, quote=False),
    )
    out = ROOT / spec["output"]
    out.write_text(html_text, encoding="utf-8")
    print(f"built {out.name} ({len(html_text)} bytes)")


def main() -> None:
    for spec in ARTICLES:
        build_article(spec)


if __name__ == "__main__":
    main()
