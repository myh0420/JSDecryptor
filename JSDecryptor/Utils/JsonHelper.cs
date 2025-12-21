using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace JSDecryptor.Utils
{
    /// <summary>
    /// JSON处理工具类
    /// 提供JSON的序列化、反序列化、格式化和验证功能
    /// </summary>
    public static class JsonHelper
    {
        /// <summary>
        /// 默认的JSON序列化设置
        /// </summary>
        private static readonly JsonSerializerSettings DefaultSettings = new()
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatHandling = DateFormatHandling.IsoDateFormat
        };

        /// <summary>
        /// 格式化JSON字符串
        /// </summary>
        /// <param name="json">JSON字符串</param>
        /// <returns>格式化后的JSON字符串</returns>
        public static string FormatJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return json;

            try
            {
                var parsedJson = JToken.Parse(json);
                return parsedJson.ToString(Formatting.Indented);
            }
            catch (JsonReaderException)
            {
                // 如果不是有效的JSON，返回原始字符串
                return json;
            }
        }

        /// <summary>
        /// 压缩JSON字符串（移除不必要的空格）
        /// </summary>
        /// <param name="json">JSON字符串</param>
        /// <returns>压缩后的JSON字符串</returns>
        public static string MinifyJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return json;

            try
            {
                var parsedJson = JToken.Parse(json);
                return parsedJson.ToString(Formatting.None);
            }
            catch (JsonReaderException)
            {
                return json;
            }
        }

        /// <summary>
        /// 验证JSON字符串是否有效
        /// </summary>
        /// <param name="json">JSON字符串</param>
        /// <returns>如果JSON有效返回true，否则返回false</returns>
        public static bool IsValidJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                JToken.Parse(json);
                return true;
            }
            catch (JsonReaderException)
            {
                return false;
            }
        }

        /// <summary>
        /// 安全地反序列化JSON字符串
        /// </summary>
        /// <typeparam name="T">目标类型</typeparam>
        /// <param name="json">JSON字符串</param>
        /// <param name="defaultValue">默认值</param>
        /// <returns>反序列化的对象</returns>
        public static T SafeDeserialize<T>(string json, T defaultValue)
        {
            if (string.IsNullOrWhiteSpace(json))
                return defaultValue;

            try
            {
                return JsonConvert.DeserializeObject<T>(json, DefaultSettings)??defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        /// <summary>
        /// 安全地序列化对象为JSON字符串
        /// </summary>
        /// <param name="obj">要序列化的对象</param>
        /// <param name="formatting">格式化选项</param>
        /// <returns>JSON字符串</returns>
        public static string SafeSerialize(object obj, Formatting formatting = Formatting.Indented)
        {
            if (obj == null)
                return "null";

            try
            {
                var settings = new JsonSerializerSettings
                {
                    Formatting = formatting,
                    NullValueHandling = NullValueHandling.Ignore
                };

                return JsonConvert.SerializeObject(obj, settings);
            }
            catch
            {
                return "null";
            }
        }

        /// <summary>
        /// 从JSON字符串中提取指定路径的值
        /// </summary>
        /// <typeparam name="T">值的类型</typeparam>
        /// <param name="json">JSON字符串</param>
        /// <param name="path">JSON路径</param>
        /// <param name="defaultValue">默认值</param>
        /// <returns>提取的值或默认值</returns>
        public static T ExtractValue<T>(string json, string path, T defaultValue)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(path))
                return defaultValue;

            try
            {
                var token = JToken.Parse(json);
                var selectedToken = token.SelectToken(path);

                if (selectedToken == null || selectedToken.Type == JTokenType.Null)
                    return defaultValue;

                return selectedToken.Value<T>() ?? defaultValue;
                //return selectedToken != null ? selectedToken.Value<T>() : defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        /// <summary>
        /// 合并多个JSON对象
        /// </summary>
        /// <param name="jsonObjects">JSON对象数组</param>
        /// <returns>合并后的JSON字符串</returns>
        public static string MergeJsonObjects(params string[] jsonObjects)
        {
            var result = new JObject();

            foreach (var json in jsonObjects)
            {
                if (string.IsNullOrWhiteSpace(json))
                    continue;

                try
                {
                    var token = JToken.Parse(json);
                    if (token is JObject obj)
                    {
                        result.Merge(obj, new JsonMergeSettings
                        {
                            MergeArrayHandling = MergeArrayHandling.Union
                        });
                    }
                }
                catch
                {
                    // 忽略解析失败的JSON
                }
            }

            return result.ToString(Formatting.Indented);
        }

        /// <summary>
        /// 比较两个JSON字符串是否在语义上相等
        /// </summary>
        /// <param name="json1">第一个JSON字符串</param>
        /// <param name="json2">第二个JSON字符串</param>
        /// <returns>如果相等返回true，否则返回false</returns>
        public static bool JsonEquals(string json1, string json2)
        {
            if (json1 == json2)
                return true;

            if (string.IsNullOrWhiteSpace(json1) || string.IsNullOrWhiteSpace(json2))
                return false;

            try
            {
                var token1 = JToken.Parse(json1);
                var token2 = JToken.Parse(json2);
                
                return JToken.DeepEquals(token1, token2);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 从JSON字符串中移除指定路径的属性
        /// </summary>
        /// <param name="json">JSON字符串</param>
        /// <param name="path">要移除的属性路径</param>
        /// <returns>移除属性后的JSON字符串</returns>
        public static string RemoveProperty(string json, string path)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(path))
                return json;

            try
            {
                var token = JToken.Parse(json);
                var propertyToRemove = token.SelectToken(path);

                if (propertyToRemove?.Parent is JProperty property)
                {
                    property.Remove();
                }

                return token.ToString(Formatting.Indented);
            }
            catch
            {
                return json;
            }
        }

        /// <summary>
        /// 获取JSON字符串中的所有键
        /// </summary>
        /// <param name="json">JSON字符串</param>
        /// <returns>所有键的列表</returns>
        public static List<string> GetAllKeys(string json)
        {
            var keys = new List<string>();

            if (string.IsNullOrWhiteSpace(json))
                return keys;

            try
            {
                var token = JToken.Parse(json);
                CollectKeys(token, "", keys);
                return keys;
            }
            catch
            {
                return keys;
            }
        }

        /// <summary>
        /// 递归收集所有键
        /// </summary>
        private static void CollectKeys(JToken token, string currentPath, List<string> keys)
        {
            switch (token.Type)
            {
                case JTokenType.Object:
                    foreach (var property in token.Children<JProperty>())
                    {
                        var newPath = string.IsNullOrEmpty(currentPath) ? property.Name : $"{currentPath}.{property.Name}";
                        keys.Add(newPath);
                        CollectKeys(property.Value, newPath, keys);
                    }
                    break;

                case JTokenType.Array:
                    int index = 0;
                    foreach (var child in token.Children())
                    {
                        var newPath = $"{currentPath}[{index}]";
                        CollectKeys(child, newPath, keys);
                        index++;
                    }
                    break;
            }
        }
    }
}