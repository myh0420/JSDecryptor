# 架构与处理链路

## 1. 模块划分

```text
JSDecryptor/
├── Core/              # 门面与编排
│   ├── ApplicationCore          # 基础处理：解密、解压、反混淆、批量
│   ├── EnhancedApplicationCore  # 在基础核心上增加缓存、插件、并行页处理
│   ├── SecureApplicationCore    # 在增强核心外增加输入/路径/异常安全处理
│   └── ProcessingDirectoryGuard # 安全门面的输出目录准备
├── Crypto/            # 加密识别与解密（CryptoJS OpenSSL 等）
├── Decompression/     # GZip/Deflate 解压、解压上限护栏与压缩还原插件
├── Deobfuscation/     # 基础/高级反混淆、Packer、AST 校验与 AST 变换
├── Network/           # 资源收集、SSRF 防护、robots.txt、HTML 相对地址解析
├── Security/          # 输入校验、文件系统安全、恶意代码检测
├── Utils/             # 文件、日志、缓存、批量输出路径
└── Program.cs         # CLI 入口
```

## 2. 单脚本处理链路

`ApplicationCore.ProcessScriptAsync` 是最小处理单元，顺序固定：

1. **解密**：`DecryptionService.AutoDecrypt(content, sourceUrl, passphrase)`。`passphrase` 优先，其次按 `sourceUrl` 查密钥库。
2. **解压缩**：`CompressionService.AutoDecompressFromBase64`。失败时退回解密后的原文，不把整个脚本判失败。
3. **混淆评分**：`JsDeobfuscator.CalculateObfuscationScore`。
4. **基础反混淆**：评分 `> 30` 时执行，包含字符串/转义还原、Packer 解包、eval 字面量内联、RegExp 构造内联、空块/空语句与未使用变量删除等。转义还原已改用 `AstStringEscapeDecoder`，只改字符串字面量，注释、正则和模板字符串保持原样；未使用变量删除已改用 `AstUnusedVariableRemover`（`includeGlobalScope: true`，只处理顶层 `var`）；引用计数按 AST 判断，属性名/对象键/标签不算引用，模板字符串 `${...}` 算引用。`DecryptionService.HandleJSObfuscation` 的简单字符串/eval 处理复用同一对 AST 实现，避免库层与 CLI 行为分叉。
5. **高级反混淆**：评分 `> 60` 时执行，包含数组还原、常量传播、死代码清理、AST 变换等。数组还原、函数解包、eval 字面量内联、RegExp 构造内联、空块/空语句删除、表达式简化、常量传播与未使用变量删除均已迁移到 AST：数组只内联纯字面量数组且要求所有引用都是范围内的数字下标；函数解包只处理零参、无 `return`/声明/`this`/`arguments` 的函数，并且函数只能以零实参调用形式出现；eval 只展开语句位置、纯字符串字面量、内容可独立解析且无声明的直接调用；RegExp 构造只在模式与 flags 都是字面量时转换，并按字面量规则转义 `/` 与行终止符；空块只删语句列表里的空块，空对象字面量与循环/条件子语句保留；三元表达式只折叠布尔常量条件；常量传播只替换函数内、从未被写入、引用都在声明之后的字面量变量；未使用变量删除只删函数内部、单声明、字面量初始化、全文无引用的变量。每个阶段仍走统一的语法校验与字符串字面量护栏（eval / RegExp 内联允许源码字符串转为字面量），异常时跳过该阶段并记录到 `Warnings`。
6. **结果组装**：记录 `FinalContent`、压缩率、各阶段是否命中。

每个阶段之间都有取消检查；取消不会被包装成“处理失败”。

CLI 默认只调用 `DecryptionService.AutoDecrypt`（解密 + 解压）；加 `--deobfuscate` 后改为调用 `ApplicationCore.ProcessScriptAsync`，与库层走同一条五段链路，并传入 `forceDeobfuscation: true`，跳过 30/60 的评分门槛。

`EnhancedApplicationCore.ProcessScriptOptimizedAsync` 在这条链路外增加：

- 内容哈希缓存，缓存键包含内容、口令和 `sourceUrl`（未给口令时）；
- 只缓存成功结果（`shouldCache: r => r.Success`）；
- 插件链处理（代码美化、恶意检测、质量评估等）。

## 3. 三条入口

### URL

```text
URL
 → ResourceCollector / AdvancedResourceCollector
 → SSRF 校验 + robots.txt 判定
 → 页面、内嵌脚本、外部脚本、JSON/CSS/图片资源
 → EnhancedApplicationCore 并行处理页面
 → ApplicationCore.ProcessScriptAsync
 → 保存页面结果与 performance_report.txt
```

`EnhancedApplicationCore.ProcessUrlOptimizedAsync` 的 `Success` 表示“至少一个脚本处理成功”，不是“页面抓取成功”。

### 单文件

```text
文件路径
 → 文件是否存在
 → FileHelper.ReadScriptAsync（默认上限 64MB，超限在读取前拒绝）
 → ProcessScriptAsync
 → 可选写出到指定目录
```

单文件入口不会扫描同目录的其他文件。

### 目录批量

`ApplicationCore.ProcessDirectoryAsync`：

- 库入口固定递归枚举子目录（跳过不可访问目录与符号链接/目录联接），不提供“只处理一层”开关；
- CLI 的 `-d` 默认只处理一层，需显式 `--recursive` 才递归；
- 库层默认 4 路并发，可传 `maxDegreeOfParallelism: 1` 退回串行；CLI `-d` 默认 1 路，`--jobs N` 限制在 1..8；
- 结果顺序与枚举顺序一致；
- 单个文件读取/处理异常只记一条失败，不中断整批；
- `retainContents:false` + 输出目录时，每处理完一个文件立即落盘并释放内容。

`EnhancedApplicationCore.ProcessDirectoryOptimizedAsync` 同样递归枚举，额外支持每批 50 个文件的批处理、开销统计和即时落盘。

## 4. 三套核心门面的关系

| 门面 | 定位 | 是否带安全校验 | 典型用途 |
| --- | --- | --- | --- |
| `ApplicationCore` | 基础能力 | 否 | 库内最小处理单元、批量 |
| `EnhancedApplicationCore` | 基础 + 缓存 + 插件 + 并行 | 否 | 常规库调用、URL 页面处理 |
| `SecureApplicationCore` | 增强核心的安全包装 | 是 | 处理不可信 URL、文件路径、内存内容 |

`SecureApplicationCore` 内部持有一个 `EnhancedApplicationCore`，负责：

- `InputValidator.ValidateUrlAsync` / `ValidateContent` / `ValidateDirectoryPath`；
- `ProcessingDirectoryGuard` 统一准备输出目录；
- `SecureExceptionHandler` 把异常转成用户可读错误，不泄露内部细节；
- 取消异常原样向上抛，不转成安全错误。

## 5. 输出路径规则

批量输出统一走 `BatchOutputPath.Build`：

- 保留输入目录下的相对结构；
- `.gz` 输入去掉压缩后缀（`app.js.gz` → `app.js`）；
- 同目录同名时自动编号（`app_2.js`、`app_3.js`），不覆盖已有文件；
- 使用大小写不敏感的已用路径集合，避免 Windows 上仅大小写不同的冲突。

## 6. 依赖与约束

- `Acornima` 1.9.3：JavaScript 解析与 AST 校验；**没有代码生成器**，AST 变换只能按 `Node.Start/End` 对原文切片。
- `Microsoft.Extensions.DependencyInjection`：CLI 组合根。
- `Newtonsoft.Json`：JSON 资源与报告。
- `System.Security.Cryptography.ProtectedData`：密钥保护。
- 测试项目通过 `InternalsVisibleTo("JSDecryptor.Tests")` 访问 `internal` 类型。

## 7. 相关文档

- [命令行使用](cli.md)
- [取消与超时](cancellation.md)
- [AST 死代码消除与变量重命名](ast-transforms.md)
- [robots.txt 策略](robots.md)
- [输出目录与批量路径](output-directory.md)
