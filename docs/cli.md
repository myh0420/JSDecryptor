# 命令行使用

## 1. 入口与参数

```text
JSDecryptor <URL> [--out <目录>] [-k <口令>] [--ignore-robots] [--deobfuscate]
JSDecryptor -f <文件路径> [-k <口令>] [--out <输出文件>] [--deobfuscate]
JSDecryptor -d <目录> [--out <目录>] [-k <口令>] [--recursive] [--jobs N] [--verbose] [--json] [--deobfuscate]
JSDecryptor -e <加密内容> [-k <口令>] [--out <输出文件>] [--json] [--deobfuscate]
JSDecryptor -i
JSDecryptor -b
JSDecryptor -h | --help
```

| 参数 | 作用 | 适用入口 |
| --- | --- | --- |
| `--out` | URL/目录模式为输出目录；`-f`/`-e` 为输出文件 | 全部处理入口 |
| `-k` / `--key` | 解密口令，等价于库层 `passphrase` | URL、`-f`、`-d`、`-e` |
| `--ignore-robots` | 关闭 robots.txt 判定 | URL |
| `--recursive` | 递归子目录，并保留相对目录结构 | `-d` |
| `--jobs N` | 并发数，读取后限制在 `1..8`，非法值退回 1 | `-d` |
| `--verbose` | 逐文件回显处理结果 | `-d` |
| `--json` | 只输出 JSON，不打印横幅和摘要文字 | `-d`、`-f`、`-e` |
| `--deobfuscate` | 解密/解压后继续做混淆评分与反混淆，走完整的五段链路 | URL、`-f`、`-d`、`-e` |
| `--recursive` / `--jobs` / `--verbose` | 仅目录批量识别 | `-d` |

`--json` 与 `--verbose` 同时使用时，逐文件回显会自动静默，保证 stdout 是纯 JSON。

> 默认只执行“解密 + 解压”，不改变脚本内容；加上 `--deobfuscate` 后走 `ApplicationCore.ProcessScriptAsync` 的完整链路（混淆评分 → 基础反混淆 → 高级反混淆），并且不再受评分门槛限制，低评分脚本也会执行反混淆。`--json` 会额外输出 `obfuscationScore`、`decompressionApplied`、`basicDeobfuscationApplied`、`advancedDeobfuscationApplied`，以及 `deobfuscationWarnings`（被语义护栏拦下的阶段说明，无告警时为 `[]`）。

> `-f` 默认只读取 64MB 以内的文件，超过时在读取前报错。普通 AES 路径要求 `-k` 是 16/24/32 字节的原始密钥；从口令派生密钥请使用 CryptoJS OpenSSL 格式。

## 2. 退出码

| 退出码 | 含义 |
| --- | --- |
| `0` | 本次运行全部成功 |
| `1` | 参数错误，或存在解密/处理失败的文件 |

`--json` 模式退出码含义相同，便于 CI 和批处理脚本判断。

## 3. 常用示例

```powershell
# URL：默认遵守 robots.txt
JSDecryptor https://example.com --out .\output

# 已获得授权、明确需要忽略 robots.txt
JSDecryptor https://example.com --out .\output --ignore-robots

# 单文件解密；--out 是输出文件，不是目录
JSDecryptor -f .\encrypted.js -k "secret" --out .\decrypted.js

# 单文件走完整链路：解密后继续做混淆评分与反混淆
JSDecryptor -f .\packed.js --deobfuscate --out .\readable.js

# 目录批量也开启反混淆
JSDecryptor -d .\scripts --out .\output --recursive --deobfuscate

# 直接解密内容
JSDecryptor -e "U2FsdGVkX1..." -k "secret"

# 目录批量：默认只处理一层
JSDecryptor -d .\scripts --out .\output

# 递归 + 4 路并发 + 逐文件回显
JSDecryptor -d .\scripts --out .\output --recursive --jobs 4 --verbose

# 纯 JSON，供脚本消费
JSDecryptor -d .\scripts --out .\output --recursive --json
```

## 4. 目录批量的行为

- 默认只处理输入目录第一层，`--recursive` 才递归。
- 递归时自动跳过 `.git`、`node_modules`，以及 `.bak` / `.tmp` 中间文件。
- 非 GZip 的二进制文件（图片、压缩包等）和超过 **64MB** 的文件会跳过，计入 `skipped`，不算失败。
- 单次最多处理 **100,000** 个文件，超过直接报错退出，避免误选盘符根目录后长时间空转。
- 输入目录与输出目录不能相同。
- `.gz` 输入解压后去掉后缀；同名文件自动编号，不覆盖已有文件。
- JSON 汇总包含 `total / succeeded / failed / skipped`，结果按相对路径排序，便于复现。

## 5. 取消

批量处理按 `Ctrl+C`：

- 不再调度新文件；
- 正在处理的文件在下一个阶段边界抛出 `OperationCanceledException`；
- 不会被记成“这个文件失败”；
- `--json` 输出 `{"success":false,"error":"操作已取消"}`。

详细语义见 [取消与超时](cancellation.md)。

## 6. robots.txt

URL 入口默认请求并遵守目标站点的 `robots.txt`：

- 4xx/5xx/超时/网络错误按允许降级；
- 每个 origin 缓存一次解析结果；
- 支持 `User-agent`、`Allow`、`Disallow`、`*` 通配、`$` 结尾锚点；
- `--ignore-robots` 只关闭判定，不改变 SSRF 校验。

详细规则见 [robots.txt 策略](robots.md)。
