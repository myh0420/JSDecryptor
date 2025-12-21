using System.Reflection;
using System.IO;

namespace JSDecryptor.Core
{
    /// <summary>
    /// 插件接口
    /// </summary>
    public interface IJsDecryptorPlugin
    {
        string Name { get; }
        string Version { get; }
        string Description { get; }

        bool CanHandle(string content);
        PluginResult Process(string content, PluginContext context);
    }

    /// <summary>
    /// 插件结果
    /// </summary>
    public class PluginResult
    {
        public bool Success { get; set; }
        public string ProcessedContent { get; set; } = string.Empty;
        public Dictionary<string, object> Metadata { get; set; } = [];
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; }
    }

    /// <summary>
    /// 插件上下文
    /// </summary>
    public class PluginContext
    {
        public string SourceUrl { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public Dictionary<string, object> Parameters { get; set; } = [];
        public IJsDecryptorLogger? Logger { get; set; }
    }

    /// <summary>
    /// 插件系统
    /// 提供插件加载、注册和内容处理功能，支持模块化扩展系统功能
    /// </summary>
    /// <param name="logger">日志记录器，用于记录插件系统的运行状态</param>
    public class PluginSystem(IJsDecryptorLogger? logger = null)
    {
        private readonly List<IJsDecryptorPlugin> _plugins = [];
        private readonly IJsDecryptorLogger? _logger = logger;

        /// <summary>
        /// 从指定目录加载所有插件
        /// </summary>
        /// <param name="pluginsDirectory">插件所在目录，默认值为"Plugins"</param>
        /// <remarks>
        /// 该方法会扫描指定目录下的所有.dll文件，查找实现了IJsDecryptorPlugin接口的类型，并创建其实例
        /// 如果目录不存在，会记录日志并返回
        /// </remarks>
        public void LoadPlugins(string pluginsDirectory = "Plugins")
        {
            if (!Directory.Exists(pluginsDirectory))
            {
                _logger?.Info($"插件目录不存在: {pluginsDirectory}");
                return;
            }

            var dllFiles = Directory.GetFiles(pluginsDirectory, "*.dll");
            foreach (var dllFile in dllFiles)
            {
                try
                {
                    var assembly = Assembly.LoadFrom(dllFile);
                    var pluginTypes = assembly.GetTypes()
                        .Where(t => typeof(IJsDecryptorPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

                    foreach (var pluginType in pluginTypes)
                    {
                        try
                        {
                            if (Activator.CreateInstance(pluginType) is IJsDecryptorPlugin plugin)
                            {
                                _plugins.Add(plugin);
                                _logger?.Info($"加载插件: {plugin.Name} v{plugin.Version}");
                            }

                        }
                        catch (Exception ex)
                        {
                            _logger?.Error($"创建插件实例失败: {pluginType.Name}", ex);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Error($"加载插件程序集失败: {dllFile}", ex);
                }
            }

            _logger?.Info($"共加载 {_plugins.Count} 个插件");
        }

        /// <summary>
        /// 注册插件
        /// </summary>
        public void RegisterPlugin(IJsDecryptorPlugin plugin)
        {
            _plugins.Add(plugin);
            _logger?.Info($"注册插件: {plugin.Name}");
        }

        /// <summary>
        /// 处理内容
        /// </summary>
        public PluginProcessResult ProcessContent(string content, PluginContext context)
        {
            var result = new PluginProcessResult
            {
                OriginalContent = content,
                FinalContent = content
            };

            var applicablePlugins = _plugins.Where(p => p.CanHandle(content)).ToList();
            result.ApplicablePlugins = [.. applicablePlugins.Select(p => p.Name)];

            foreach (var plugin in applicablePlugins)
            {
                try
                {
                    _logger?.Info($"应用插件: {plugin.Name}");
                    var pluginResult = plugin.Process(result.FinalContent, context);

                    result.PluginResults[plugin.Name] = pluginResult;

                    if (pluginResult.Success && !string.IsNullOrEmpty(pluginResult.ProcessedContent))
                    {
                        result.FinalContent = pluginResult.ProcessedContent;
                        result.SuccessfulPlugins.Add(plugin.Name);
                    }
                    else
                    {
                        result.FailedPlugins.Add(plugin.Name);
                        _logger?.Warning($"插件处理失败: {plugin.Name} - {pluginResult.ErrorMessage}");
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Error($"插件执行异常: {plugin.Name}", ex);
                    result.FailedPlugins.Add(plugin.Name);
                }
            }

            return result;
        }

        /// <summary>
        /// 获取插件信息
        /// </summary>
        public List<PluginInfo> GetPluginInfo()
        {
            return [.. _plugins.Select(p => new PluginInfo
            {
                Name = p.Name,
                Version = p.Version,
                Description = p.Description
            })];
        }
    }

    /// <summary>
    /// 插件处理结果
    /// </summary>
    public class PluginProcessResult
    {
        public string OriginalContent { get; set; } = string.Empty;
        public string FinalContent { get; set; } = string.Empty;
        public List<string> ApplicablePlugins { get; set; } = [];
        public List<string> SuccessfulPlugins { get; set; } = [];
        public List<string> FailedPlugins { get; set; } = [];
        public Dictionary<string, PluginResult> PluginResults { get; set; } = [];
    }

    /// <summary>
    /// 插件信息
    /// </summary>
    public class PluginInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// 插件日志接口
    /// </summary>
    public interface IJsDecryptorLogger
    {
        void Info(string message);
        void Warning(string message);
        void Error(string message, Exception? ex = null);
    }
}