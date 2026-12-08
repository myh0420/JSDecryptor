# 输出目录与批量路径

## 1. 安全门面的目录准备

`ProcessingDirectoryGuard` 是 `internal` 类型，只被 `SecureApplicationCore` 的三个入口使用：

- `ProcessUrlSecurelyAsync`
- `ProcessFileSecurelyAsync`
- `ProcessContentSecurelyAsync`

规则：

1. **显式传入目录**
   - 调用 `InputValidator.ValidateDirectoryPath(outputDirectory, allowCreate: true)`；
   - 路径规范化后返回；
   - 目录不存在时尝试创建；
   - 路径是已存在的文件、无法创建（如非法盘符或无权限）时，返回 `false`；
   - 错误信息格式为 `输出目录验证失败: ...`，不会进入实际处理。
2. **未传入目录**
   - 调用 `FileSystemSecurityManager.CreateSecureWorkspace`；
   - 工作空间名格式：`{prefix}_{yyyyMMdd_HHmmss}`；
   - 路径为 `GetDefaultOutputRoot()/JSDecryptor/{workspaceName}`；
   - `GetDefaultOutputRoot()` 优先当前工作目录，从系统盘启动时回退到程序目录，避免默认写入系统盘；
   - 创建后调用 `SecureDirectory` 限制目录权限，并记入 `_createdWorkspaces`。

> 这套守卫只覆盖安全门面。`ApplicationCore` / `EnhancedApplicationCore` 的显式输出目录由各自保存逻辑处理，规则不完全相同。

## 2. 输出路径是文件时的行为

```csharp
using var core = new SecureApplicationCore();

var result = await core.ProcessFileSecurelyAsync(
    @"D:\samples\app.js",
    @"D:\samples\out.js");

// result.Success == false
// result.ErrorMessage 包含“输出目录验证失败”
```

关键点是**在处理前拒绝**，不会先解密、反混淆，最后才在写文件时报错。

## 3. 批量输出路径规则

`BatchOutputPath.Build` 被 `ApplicationCore` 和 `EnhancedApplicationCore` 的批量保存共用。

输入：

- 输出根目录；
- 输入根目录；
- 当前文件完整路径；
- 序号；
- 已用路径集合。

规则：

1. 计算文件相对输入根目录的路径，保留子目录结构；
2. `.gz` 输入去掉压缩后缀：`app.js.gz` → `app.js`；
3. 目标路径已存在时追加编号：`app_2.js`、`app_3.js`；
4. 已用路径集合使用 `StringComparer.OrdinalIgnoreCase`，避免 Windows 上仅大小写不同的冲突；
5. 不覆盖已有文件，也不覆盖同一批次中先生成的同名结果。

示例：

```text
输入：
  src/a/x.js
  src/b/x.js
  src/c/app.js.gz

输出：
  out/a/x.js
  out/b/x.js
  out/c/app.js
```

如果 `out/a/x.js` 已存在，则新结果写为 `out/a/x_2.js`。

## 4. 即时落盘与内存

`ProcessDirectoryAsync` / `ProcessDirectoryOptimizedAsync` 支持 `retainContents: false`：

- 指定输出目录时，每处理完一个文件立即写出；
- 写出成功后清空 `OriginalContent` / `FinalContent`，避免整目录处理时内存线性增长；
- 写出失败时保留内容，至少在返回结果里还能拿到解密结果；
- 适合上万文件的目录，但如果调用方需要事后读取全部内容，应保持 `retainContents: true`。

## 5. CLI 的输出差异

| 入口 | `--out` 含义 | 未指定时 |
| --- | --- | --- |
| URL | 输出目录 | 使用默认输出根目录 |
| `-d` | 输出目录 | 使用默认输出根目录 |
| `-f` | 输出文件 | 只打印结果，不写文件 |
| `-e` | 输出文件 | 只打印结果，不写文件 |

`-d` 不允许输出目录与输入目录相同；相同会直接报错，避免边读边写。

## 6. 测试覆盖

- `SecureApplicationCoreTests.ProcessFile_OutputPathPointsToFile_IsRejectedBeforeProcessing`：输出路径指向已存在文件时，`Success=false` 且错误包含“输出目录验证失败”。
- `BatchGzipTests`：`BatchOutputPath` 的 `.gz` 去后缀、同名编号、批量 GZip 处理。
- `OrderAndReportTests`：批量结果顺序、报告生成等。
