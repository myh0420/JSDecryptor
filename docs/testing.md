# 测试与验证

## 1. 当前基线

| 项目 | 值 |
| --- | --- |
| 目标框架 | `net8.0` |
| 测试框架 | xUnit |
| 测试结果 | **273 通过 / 0 失败 / 0 跳过** |
| 测试方法数 | 249 个 `[Fact]` / `[Theory]`，Theory 展开后 273 个用例 |
| 构建 | 0 警告、0 错误 |

> 测试数量会随功能增加变化，以 `dotnet test` 实际输出为准。

## 2. 运行方式

```powershell
cd D:\Work\NET_Work\JSDecryptor

# 构建
dotnet build JSDecryptor.sln -c Release --no-restore

# 跑测试（复用构建产物）
dotnet test JSDecryptor.Tests\JSDecryptor.Tests.csproj -c Release --no-build

# 只跑某一类
dotnet test JSDecryptor.Tests\JSDecryptor.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~CancellationTests"
```

## 3. 测试分层

| 领域 | 主要文件 | 覆盖内容 |
| --- | --- | --- |
| 解密 | `CryptoJsOpenSslTests.cs` | CryptoJS OpenSSL 格式、口令、错误口令、格式识别 |
| 解压 | `DecompressionTests.cs`、`BatchGzipTests.cs` | GZip/Deflate、Base64 压缩负载、`.gz` 批量与路径规则 |
| 反混淆 | `PackerDecoderTests.cs`、`CoreRegressionTests.cs`、`AstTransformTests.cs`、`DeobfuscationSemanticGuardTests.cs`、`DeadCodeRemovalTests.cs`、`AstConstantPropagatorTests.cs`、`AstConditionalSimplificationTests.cs`、`AstArrayLiteralInlinerTests.cs`、`AstFunctionUnwrapperTests.cs`、`AstEvalLiteralInlinerTests.cs`、`AstEmptyStatementRemoverTests.cs`、`AstRegExpConstructorInlinerTests.cs`、`AstStringEscapeDecoderTests.cs` | Packer 解包、AST 校验、死代码、变量重命名、回滚、字符串字面量护栏、未使用变量、常量传播、三元折叠、数组内联、零参函数解包、eval 字面量内联、空块与空语句删除、RegExp 构造内联、字符串转义还原 |
| 网络 | `NetworkLimitTests.cs`、`RobotsTests.cs` | 响应体上限、外部脚本限制、robots 解析/缓存/降级 |
| 安全 | `InputValidatorTests.cs`、`SecureApplicationCoreTests.cs` | URL/内容/路径校验、输出目录为文件时拒绝 |
| 批量与报告 | `BatchGzipTests.cs`、`OrderAndReportTests.cs` | 结果顺序、耗时、报告、缓存失败不缓存 |
| 取消 | `CancellationTests.cs` | 预取消、批量取消、两个反混淆器、增强核心 |
| 工具 | `FileHelperTests.cs`、`LoggerTests.cs` | 安全读写、日志、路径处理 |
| 插件 | `CodeBeautifierPluginTests.cs`、`CompressionRestorePluginTests.cs` | 代码美化、压缩还原插件 |

## 4. 本轮新增用例

### `DeobfuscationSemanticGuardTests.cs`

- 转义字面量（`\x` / `\u` / `\n` / `\'`）能被正确还原；
- `"a" + "b"` 化简为 `"ab"` 视为保留；
- 字符串大面积消失（`secret` / `token` / `value` 同时丢失）判定为破坏语义；
- 未被引用的数组元素随声明消失属于允许范围；
- 长度 ≥ 12 的字符串整段消失时，即使只丢一个也拒绝该阶段。

### `DeadCodeRemovalTests.cs`

- 函数内、只声明一次、字面量初始化且无引用的变量会被删除；
- 顶层 `var` 保留，不改变全局属性语义；
- 被引用、被嵌套函数捕获的变量保留；
- 初始化器是 `foo()` 这类有副作用的调用时保留；
- 含 `eval` 的动态作用域整段跳过。

### `AstConditionalSimplificationTests.cs`

- `true ? a : b`、`false ? a : b` 折叠为对应分支；
- `!0` / `!1` 作为条件同样折叠；
- 非布尔常量条件保持原样；
- 字符串里的 `'true?1:2'` 不被改写。

### `AstConstantPropagatorTests.cs`

- 函数内字面量变量被替换到引用处；
- 被重新赋值、`++` 自增的变量不传播；
- 声明之前的引用不传播（避免 TDZ / `undefined` 语义变化）；
- 顶层变量不传播；
- 对象键 `{x: x}` 的键不替换、值替换；
- 局部写入会阻止整个变量传播。

### `AstTransformTests.cs`

- 常量 `if` 折叠：`false` / `true` / `!0` / `!1`；
- 无花括号 `if` 删除后用 `;` 占位，结果仍可解析；
- `return` 后纯表达式尾部删除；
- 被删分支含声明、尾部含声明时保持原样；
- `eval` / `with` / 语法错误时回滚；
- `document.getElementById` → `element`、字符串 → `text`；
- 属性访问、对象键、嵌套遮蔽、全局变量、`eval` 场景跳过；
- 新名字冲突生成 `text_2`；
- `AdvancedDeobfuscator` 的死代码消除与变量重命名集成路径；
- 对象简写 `{a}` 不被正则兜底改名，参数和对象形状保持原样。

### `AstFunctionUnwrapperTests.cs`

- 单表达式函数体内联，声明删除；
- 多语句函数体在语句位置替换为块；
- 多语句函数体出现在表达式位置时保留；
- 带参数、含 `return`、被当值传递、递归、带实参调用的函数全部保留。

### `AstArrayLiteralInlinerTests.cs`

- 纯字面量数组按数字下标内联，声明无引用后删除；
- 元素里带逗号、右方括号时按 AST 切片保留；
- 存在动态下标 `a[i]` 时整组保留；
- 下标越界时整组保留；
- 元素被赋值时整组保留。

### `AstEvalLiteralInlinerTests.cs`

- 语句位置的 `eval("a();b();")` 展开为两条语句，并进入 `eval 内联` 阶段；
- 函数体里的 `eval('g();')` 同样展开；
- `if(x)eval('a();b();')` 保留：展开会让第二条语句脱离条件；
- `var x=eval('1+2')`、`eval(payload)` 保留；
- `window.eval(...)` 保留：间接调用作用域不同；
- 内容含声明、嵌套 `eval`、无法解析时保留；
- 空字符串 `eval('')` 变成空语句。

### `AstEmptyStatementRemoverTests.cs`

- Program / 函数体 / 代码块 / switch case 语句列表里的空块与空语句被删除；
- 对象字面量 `{}`、空函数体 `function f(){}` 保留；
- `while(x);`、`if(x){}else{}`、`l:;` 保留，删掉会改变控制流；
- 死代码阶段遇到空对象字面量不再被语法护栏整体跳过。

### `AstRegExpConstructorInlinerTests.cs`

- `new RegExp("a/b")` → `/a\/b/`，已经转义的 `a\/b` 不重复加反斜杠；
- `\\d+` 与 `g` flags 保留；
- 空模式生成 `/(?:)/`，不会生成 `//` 注释；
- 模式里的换行转成 `\n`；
- 动态模式、动态 flags、非法或重复 flags 保留；
- 本地声明/参数 `RegExp` 时整体跳过；
- 基础反混淆遇到 `/` 模式不再整段回滚，其他字符串仍能还原。

### `AstStringEscapeDecoderTests.cs`

- `\x41`、`\u0041`、`\101` 正常还原；
- `\x22`、`\u0027`、`\x5C`、`` \x60 ``、`\x0A`、`\u2028` 保留原转义；
- 奇数个反斜杠 `\\\x41` 按顺序解析为字面反斜杠 + `A`；
- 注释、正则字面量、模板字符串不被改写；
- 字符串形式的属性键可以安全还原。

### `CoreRegressionTests.cs`（解密服务与反混淆一致性）

- `DecryptionService.HandleJSObfuscation` 遇到 `"\\x22"` 不会生成未闭合字符串；
- `window.eval(fn)` 不会被改成 `fn`，调用保留；
- `if(x)eval("a();b();")` 不展开，避免第二条语句脱离条件。

### `CoreRegressionTests.cs`（基础反混淆未使用变量）

- 顶层 `var unused=1` 在无引用时删除，仍被引用的变量保留；
- `var x=sideEffect()` 保留，避免丢掉函数调用副作用；
- `obj.x`、字符串里的 `x`、对象键 `{x:2}` 不算引用；
- 模板字符串 `${x}` 算引用，声明不会被误删。

### `CoreRegressionTests.cs`（基础反混淆转义）

- `\x41` 正常还原为 `A`；
- `\x22` / `\u0027` / `\x5C` 这类引号、反斜杠转义保留原样，避免破坏字符串边界；
- 字面反斜杠 `\\x41` 不误还原；
- 正则字面量里的 `\x2F` 不改写。

### `CoreRegressionTests.cs`（反混淆门槛）

- 低评分脚本默认不跑高级反混淆，原文保持不变；
- `forceDeobfuscation: true` 时低评分脚本也执行高级反混淆，并删除函数内未使用变量。

### `CancellationTests.cs`

- `ProcessScriptAsync` 预取消抛 `OperationCanceledException`；
- 未取消时仍成功；
- `AdvancedDeobfuscator` / `JsDeobfuscator` 预取消抛异常；
- `EnhancedApplicationCore.ProcessContentAsync` 预取消抛异常；
- `EnhancedApplicationCore.ProcessDirectoryOptimizedAsync` 预取消抛异常。

### `RobotsTests.cs`

- 前缀规则拦截；
- `Allow` 覆盖更短 `Disallow`；
- `*` 与 `$`；
- 精确 UA 优先于 `*`；
- 空 `Disallow` 允许；
- 缓存与 404 降级。

### `SecureApplicationCoreTests.cs`

- 输出路径指向已存在文件时，处理前拒绝，`Success=false`，错误包含“输出目录验证失败”。

### 安全与解析补充

- `DecompressionLimitTests.cs`：GZip / Deflate / `DecryptionService` 解压超过上限时抛 `DecompressionLimitExceededException`；上限内仍能正常还原；文件读取超过上限时在读取前拒绝；
- `AesKeyValidationTests.cs`：非法密钥长度、非法 IV 长度直接抛 `ArgumentException`，合法 16 字节密钥与 IV 可正确还原明文；
- `HtmlExtractionTests.cs`：单/双/无引号 `src`、`<base href>`、协议相对地址、`data:` 过滤、相对链接与相对资源地址解析；
- `EncryptionDetectorTests.cs`：普通文本提到 AES 不再误判；`CryptoJS.AES.encrypt(...)` 仍识别为 AES；跨行 `eval(...)` 与 `_0x` 标识符识别为混淆，单个普通 `function` 不误判；
- `NetworkCancellationTests.cs`：`CollectFromUrlAsync` 与 `DeepCollectAsync` 在预取消令牌下直接抛 `OperationCanceledException`，不会发起网络请求。

## 5. 手工冒烟检查

除单元测试外，建议对 CLI 做以下快速检查：

```powershell
# 帮助
JSDecryptor -h

# CryptoJS OpenSSL 向量
JSDecryptor -e "U2FsdGVkX1+q4SLEg5AjED8ipckXWRm7lLIIP3Qh5D9jEVXboDO7MAM2j4rzgyPT" -k "secret"

# Packer 解包
JSDecryptor -e "eval(function(p,a,c,k,e,d){e=function(c){return c};return p}('0 1=2;',4,3,'var|alert|hello'.split('|'),0,{}))"

# 完整链路：解密后继续反混淆
JSDecryptor -e "eval(function(p,a,c,k,e,d){e=function(c){return c};return p}('0 1=2;',4,3,'var|alert|hello'.split('|'),0,{}))" --deobfuscate --json

# 批量目录
JSDecryptor -d .\samples --out .\samples\out --recursive --jobs 4 --verbose
```

预期：

- `-h` 退出码 0，包含 `--ignore-robots`；
- CryptoJS 向量解出 `var a=1;console.log(a);`；
- Packer 样例解出 `var alert=hello;`；
- 加 `--deobfuscate` 后 JSON 中 `success=true`，`content` 为 `var alert=hello;`，并包含 `obfuscationScore` 等字段；
- 批量输出保留相对目录结构，同名文件自动编号。

## 6. CI

`.github/workflows/ci.yml`：

- 触发：`push` 到 `master` / `main`，以及 `pull_request`；
- 运行环境：`windows-latest`（测试含 Windows 路径/盘符断言）；
- 步骤：checkout → setup .NET 8 → restore → build Release → test Release。

## 7. 新增测试的约定

1. 测试项目通过 `JSDecryptor/Properties/AssemblyInfo.cs` 的 `InternalsVisibleTo("JSDecryptor.Tests")` 访问 `internal` 类型（如 `AstDeadCodeRemover`、`RobotsRules`、`ProcessingDirectoryGuard`）。
2. 涉及路径的测试使用临时目录，并在 `finally` 中清理；不要写系统盘固定路径。
3. 涉及网络/robots 的测试使用本地假响应或直接测解析器，避免依赖外网。
4. 取消测试使用预取消令牌，保证确定性；不要依赖 `Task.Delay` 的时序。
5. 修改行为时同时更新本文件和根 README 的测试数量。
