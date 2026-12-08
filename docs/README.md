# JSDecryptor 文档

本目录是 `JSDecryptor` 的项目文档。根目录的 [README](../README.md) 保留完整的项目介绍和示例，这里按主题拆分，便于单独查阅和维护。

## 文档索引

| 文档 | 内容 |
| --- | --- |
| [架构与处理链路](architecture.md) | 模块职责、URL/文件/批量处理流程、三套核心门面的关系 |
| [命令行使用](cli.md) | 全部命令、参数、退出码、JSON 输出和常见组合 |
| [robots.txt 策略](robots.md) | 规则解析、缓存、失败降级、接入点和配置方式 |
| [取消与超时](cancellation.md) | `CancellationToken` 的透传范围、阶段边界、异常语义 |
| [AST 死代码消除与变量重命名](ast-transforms.md) | 两类 AST 变换的规则、保守边界、回滚机制 |
| [输出目录与批量路径](output-directory.md) | 安全门面的目录校验、默认工作空间、批量重名规则 |
| [测试与验证](testing.md) | 测试分层、运行方式、当前基线和新增用例说明 |

## 当前基线

- 目标框架：`.NET 8.0`
- 解决方案：`JSDecryptor.sln`
- 主项目：`JSDecryptor/JSDecryptor.csproj`
- 测试项目：`JSDecryptor.Tests/JSDecryptor.Tests.csproj`
- 回归测试：**221 个用例通过**（以实际运行结果为准）
- 构建：0 警告、0 错误

```powershell
dotnet build JSDecryptor.sln -c Release --no-restore
dotnet test JSDecryptor.Tests\JSDecryptor.Tests.csproj -c Release --no-build
```

## 文档维护约定

1. 行为变更时同时更新对应主题文档和根 README，避免两处说法不一致。
2. 涉及具体阈值（超时、大小上限、并发数、测试数量）时写明来源，无法确认的不要凭印象填。
3. 只描述已经实现并验证过的行为；计划中或未验证的能力放到“已知边界”或“后续计划”，不要写成现状。
4. 内部类型（`internal`）在文档中明确标注，避免库调用方误以为可以直接引用。
