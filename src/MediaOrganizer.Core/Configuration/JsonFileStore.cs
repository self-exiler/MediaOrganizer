using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace MediaOrganizer.Core.Configuration;



public static class JsonFileStore
{
    
    
    private static readonly ConcurrentDictionary<string, object> SaveLocks = new(StringComparer.OrdinalIgnoreCase);

    
    
    
    
    
    public static void Save<T>(string path, T payload, JsonTypeInfo<T> typeInfo)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        lock (SaveLocks.GetOrAdd(full, _ => new object()))
        {
            
            
            var temp = full + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                
                
                using (var stream = File.Create(temp))
                {
                    JsonSerializer.Serialize(stream, payload, typeInfo);
                }
                File.Move(temp, full, overwrite: true);
            }
            catch
            {
                
                TryDeleteQuietly(temp);
                throw;
            }
        }
    }

    
    public static T? Load<T>(string path, JsonTypeInfo<T> typeInfo, Action<string>? onError = null) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize(File.ReadAllText(path), typeInfo)
                ?? throw new JsonException("配置根节点不能为 null");
        }
        catch (Exception ex)
        {
            var message = $"JSON 读取失败 {path}：{ex.Message}";
            System.Diagnostics.Debug.WriteLine(message);
            onError?.Invoke(message);
            return null;
        }
    }

    
    
    
    
    
    public static string? QuarantineCorrupt(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var target = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Move(path, target, overwrite: false);
            return target;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"隔离损坏文件失败 {path}：{ex.Message}");
            return null;
        }
    }

    private static void TryDeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"删除临时文件失败 {path}：{ex.Message}");
        }
    }
}
