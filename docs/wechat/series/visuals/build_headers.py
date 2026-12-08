from pathlib import Path
from string import Template

ROOT = Path(__file__).resolve().parent
OUT = ROOT / "series-headers"
OUT.mkdir(exist_ok=True)

ITEMS = [
    ("01", "去混淆，<br>不是<em>一键按钮</em>", "先看清一条脚本要经过几道手"),
    ("02", "先让脚本，<br><em>变回文本</em>", "解密、解压，以及失败时的退路"),
    ("03", "删之前，<br>先<em>证明能删</em>", "AST 死代码消除与变量重命名的边界"),
    ("04", "把工具，<br>放进<em>真实流程</em>", "门面、批量、安全与 162 个用例"),
]

TEMPLATE = Template("""<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  html, body { width: 1200px; height: 560px; overflow: hidden; }
  body {
    font-family: "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI", sans-serif;
    background:
      radial-gradient(760px 460px at 2% 112%, rgba(34,211,238,.14), transparent 66%),
      radial-gradient(680px 420px at 100% -12%, rgba(59,130,246,.17), transparent 68%),
      #07111f;
    color: #e6f6ff;
  }
  .wrap { position: relative; width: 1200px; height: 560px; padding: 48px 56px; }
  .grid { position: absolute; inset: 0; opacity: .22; background-image: linear-gradient(rgba(148,197,255,.07) 1px, transparent 1px), linear-gradient(90deg, rgba(148,197,255,.07) 1px, transparent 1px); background-size: 40px 40px; }
  .top { position: relative; display: flex; justify-content: space-between; align-items: center; }
  .kicker { color: #67e8f9; font-family: Consolas, monospace; font-size: 14px; letter-spacing: 3px; }
  .series { color: #6f8da3; font-family: Consolas, monospace; font-size: 13px; letter-spacing: 2px; }
  .series b { color: #a5f3fc; font-weight: 400; }
  .big { position: absolute; right: 38px; top: 92px; color: rgba(103,232,249,.075); font-family: "Segoe UI", sans-serif; font-size: 250px; line-height: .82; font-weight: 700; letter-spacing: -14px; }
  .left { position: relative; width: 860px; margin-top: 54px; }
  .bar { width: 52px; height: 3px; margin-bottom: 22px; background: #22d3ee; }
  h1 { font-size: 68px; line-height: 1.22; letter-spacing: 1px; }
  h1 em { font-style: normal; color: #67e8f9; }
  .sub { margin-top: 24px; color: #93adc0; font-size: 24px; line-height: 1.65; }
  .foot { position: absolute; left: 56px; right: 56px; bottom: 26px; display: flex; align-items: center; border-top: 1px solid rgba(148,163,184,.14); padding-top: 17px; color: #6d8ba0; font-family: Consolas, monospace; font-size: 13px; letter-spacing: 1px; }
  .dot { width: 6px; height: 6px; margin-right: 9px; border-radius: 50%; background: #22d3ee; box-shadow: 0 0 10px rgba(34,211,238,.8); }
  .spacer { flex: 1; }
  .accent { color: #fcd34d; }
</style>
</head>
<body>
<div class="wrap">
  <div class="grid"></div>
  <div class="top">
    <div class="kicker">JSDECRYPTOR / DESIGN NOTES</div>
    <div class="series">SERIES <b>$num</b> / 04</div>
  </div>
  <div class="big">$num</div>
  <div class="left">
    <div class="bar"></div>
    <h1>$title</h1>
    <div class="sub">$sub</div>
  </div>
  <div class="foot"><span class="dot"></span><span>从一行密文，到一份能读的代码</span><span class="spacer"></span><span class="accent">第 $num 篇 / 共 4 篇</span></div>
</div>
</body>
</html>
""")

for num, title, sub in ITEMS:
    path = OUT / f"series-{num}.html"
    path.write_text(TEMPLATE.substitute(num=num, title=title, sub=sub), encoding="utf-8")
    print(path.name)
