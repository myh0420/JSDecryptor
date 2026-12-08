using System.Runtime.CompilerServices;

// 允许测试项目访问内部辅助方法（例如页面结果判定、报告生成）。
// 注意：GenerateAssemblyInfo=false 只关闭自动生成，手写的程序集特性仍然生效。
[assembly: InternalsVisibleTo("JSDecryptor.Tests")]
