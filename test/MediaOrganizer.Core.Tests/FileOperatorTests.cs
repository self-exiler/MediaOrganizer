using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Sources;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core.Tests;

public class FileOperatorTests : IDisposable
{
    private readonly TempDir _src = new("mo-test-src");
    private readonly TempDir _out = new("mo-test-out");

    public void Dispose()
    {
        _src.Dispose();
        _out.Dispose();
    }

    private ArchivePlan Plan(params (string Name, DateTimeOffset Date)[] items)
    {
        var parsed = items.Select((x, i) => new ParsedFile(
            new MediaFile(Path.Combine(_src, x.Name), i + 100, Path.GetExtension(x.Name).TrimStart('.'))
            {
                Source = new LocalMediaSource(Path.Combine(_src, x.Name))
            },
            x.Date, "FileName")).ToArray();
        var result = new AnalysisResult(_src, DateTimeOffset.Now, parsed, []);
        return new ArchivePlanner(ClassificationLevel.Day).Plan(result, _out);
    }

    private static string WriteFile(string path, string content = "hello")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private Task<FileOperationResult> Run(ArchivePlan plan, FileOperation op, ExistAction exist, bool fixMtime)
        => new FileOperator(new LocalFileStorage(_out), op, exist, fixMtime).ExecuteAsync(plan);

    [Fact]
    public async Task Copy创建分级目录()
    {
        WriteFile(Path.Combine(_src, "a.jpg"));
        var plan = Plan(("a.jpg", new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);

        Assert.Equal(1, r.Succeeded);
        Assert.True(File.Exists(Path.Combine(_out, "2024", "01", "15", "a.jpg")));
        Assert.True(File.Exists(Path.Combine(_src, "a.jpg")), "copy 应保留源文件");
        Assert.Empty(Directory.GetFiles(_out, "*.mo-tmp", SearchOption.AllDirectories));
    }

    
    
    private sealed class FailingMoveStorage(IFileStorage inner) : IFileStorage
    {
        public List<string> Deleted { get; } = [];

        public Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default) => inner.ExistsAsync(relativePath, ct);

        public Task CreateDirectoryAsync(string relativePath, CancellationToken ct = default) => inner.CreateDirectoryAsync(relativePath, ct);


        public Task<long> CopyFromAsync(IMediaSource source, string relativeTarget, IProgress<long>? progress = null, CancellationToken ct = default)
            => inner.CopyFromAsync(source, relativeTarget, progress, ct);

        public Task DeleteAsync(string relativePath, CancellationToken ct = default)
        {
            Deleted.Add(relativePath);
            return inner.DeleteAsync(relativePath, ct);
        }

        public Task MoveAsync(string relativeFrom, string relativeTo, bool overwrite, CancellationToken ct = default)
            => Task.FromException(new IOException("模拟 SMB 重命名失败"));

        public Task SetModifiedUtcAsync(string relativePath, DateTime utc, CancellationToken ct = default)
            => inner.SetModifiedUtcAsync(relativePath, utc, ct);

        public void Dispose() => inner.Dispose();
    }

    [Fact]
    public async Task 改名失败后不留moTmp残留()
    {
        WriteFile(Path.Combine(_src, "a.jpg"));
        var plan = Plan(("a.jpg", new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        var storage = new FailingMoveStorage(new LocalFileStorage(_out));

        var r = await new FileOperator(storage, FileOperation.Copy, ExistAction.Skip, fixMtime: false)
            .ExecuteAsync(plan);

        Assert.Equal(1, r.Failed);
        Assert.Empty(Directory.GetFiles(_out, "*.mo-tmp", SearchOption.AllDirectories));
        Assert.Contains(storage.Deleted, d => d.EndsWith(".mo-tmp"));
        Assert.Contains("a.jpg", r.Errors[0]);
    }

    [Fact]
    public async Task Move删除源文件()
    {
        WriteFile(Path.Combine(_src, "b.jpg"));
        var plan = Plan(("b.jpg", new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        var r = await Run(plan, FileOperation.Move, ExistAction.Skip, fixMtime: false);

        Assert.Equal(1, r.Succeeded);
        Assert.True(File.Exists(Path.Combine(_out, "2024", "01", "15", "b.jpg")));
        Assert.False(File.Exists(Path.Combine(_src, "b.jpg")), "move 应删除源文件");
    }

    [Fact]
    public async Task 同名Skip跳过()
    {
        WriteFile(Path.Combine(_src, "a.jpg"), "v1");
        WriteFile(Path.Combine(_src, "dup.jpg"), "v2");
        var date = new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero);
        var plan = Plan(("a.jpg", date), ("dup.jpg", date));
        WriteFile(Path.Combine(_out, "2024", "01", "15", "dup.jpg"), "existing");

        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);
        Assert.Equal(1, r.Succeeded);
        Assert.Equal(1, r.Skipped);
    }

    [Fact]
    public async Task 同名Rename追加序号()
    {
        WriteFile(Path.Combine(_src, "a.jpg"));
        WriteFile(Path.Combine(_src, "dup.jpg"));
        var date = new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero);
        var plan = Plan(("a.jpg", date), ("dup.jpg", date));
        WriteFile(Path.Combine(_out, "2024", "01", "15", "dup.jpg"));

        var r = await Run(plan, FileOperation.Copy, ExistAction.Rename, fixMtime: false);
        Assert.Equal(2, r.Succeeded);
        Assert.Equal(1, r.Renamed);
        Assert.True(File.Exists(Path.Combine(_out, "2024", "01", "15", "dup_1.jpg")));
    }

    [Fact]
    public async Task 同名Overwrite覆盖()
    {
        WriteFile(Path.Combine(_src, "dup.jpg"), "new");
        var date = new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero);
        var plan = Plan(("dup.jpg", date));
        WriteFile(Path.Combine(_out, "2024", "01", "15", "dup.jpg"), "old");

        var r = await Run(plan, FileOperation.Copy, ExistAction.Overwrite, fixMtime: false);
        Assert.Equal(1, r.Succeeded);
        Assert.Equal(1, r.Overwritten);
        Assert.Equal("new", File.ReadAllText(Path.Combine(_out, "2024", "01", "15", "dup.jpg")));
    }

    [Fact]
    public async Task 缺失源文件计入失败()
    {
        
        var plan = Plan(("missing.jpg", new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero)));
        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);
        Assert.Equal(0, r.Succeeded);
        Assert.Equal(1, r.Failed);
        Assert.Single(r.Errors);
    }

    [Fact]
    public async Task FixMtime矫正目标文件时间()
    {
        WriteFile(Path.Combine(_src, "t.jpg"));
        var date = new DateTimeOffset(2024, 3, 20, 10, 30, 0, TimeSpan.Zero);
        var plan = Plan(("t.jpg", date));
        await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: true);

        var target = Path.Combine(_out, "2024", "03", "20", "t.jpg");
        Assert.Equal(date.UtcDateTime, File.GetLastWriteTimeUtc(target));
    }

    [Fact]
    public async Task 顺序执行全部成功()
    {
        
        for (var i = 0; i < 30; i++)
            WriteFile(Path.Combine(_src, $"f{i:00}.jpg"), $"content-{i}");
        var items = Enumerable.Range(0, 30)
            .Select(i => ($"f{i:00}.jpg", new DateTimeOffset(2024, 1, (i % 28) + 1, 0, 0, 0, TimeSpan.Zero)))
            .ToArray();
        var plan = Plan(items);
        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);

        Assert.Equal(30, r.Succeeded);
        Assert.Equal(0, r.Failed);
        for (var i = 0; i < 30; i++)
        {
            var target = Path.Combine(_out, "2024", "01", $"{i % 28 + 1:00}", $"f{i:00}.jpg");
            Assert.True(File.Exists(target), $"缺失 {target}");
            Assert.Equal($"content-{i}", File.ReadAllText(target));
        }
    }

    [Fact]
    public async Task Rename不丢文件()
    {
        
        var date = new DateTimeOffset(2024, 5, 6, 0, 0, 0, TimeSpan.Zero);
        var parsed = new List<ParsedFile>();
        for (var i = 0; i < 4; i++)
        {
            var sub = Path.Combine(_src, $"sub{i}");
            Directory.CreateDirectory(sub);
            WriteFile(Path.Combine(sub, "base.jpg"), $"v{i}");
            parsed.Add(new ParsedFile(
                new MediaFile(Path.Combine(sub, "base.jpg"), i + 100, "jpg") { Source = new LocalMediaSource(Path.Combine(sub, "base.jpg")) },
                date, "FileName"));
        }
        var result = new AnalysisResult(_src, DateTimeOffset.Now, parsed, []);
        var plan = new ArchivePlanner(ClassificationLevel.Day).Plan(result, _out);

        var r = await Run(plan, FileOperation.Copy, ExistAction.Rename, fixMtime: false);
        Assert.Equal(4, r.Succeeded);
        Assert.Equal(3, r.Renamed);
        Assert.Equal(0, r.Failed);

        var dir = Path.Combine(_out, "2024", "05", "06");
        var files = Directory.GetFiles(dir).Select(Path.GetFileName).ToHashSet();
        Assert.Contains("base.jpg", files);
        Assert.Contains("base_1.jpg", files);
        Assert.Contains("base_2.jpg", files);
        Assert.Contains("base_3.jpg", files);
        Assert.Equal(4, files.Count(f => f!.StartsWith("base")));
    }

    [Fact]
    public async Task Skip只写首个()
    {
        
        var date = new DateTimeOffset(2024, 7, 8, 0, 0, 0, TimeSpan.Zero);
        var parsed = new List<ParsedFile>();
        for (var i = 0; i < 4; i++)
        {
            var sub = Path.Combine(_src, $"skip{i}");
            Directory.CreateDirectory(sub);
            WriteFile(Path.Combine(sub, "base.jpg"), $"v{i}");
            parsed.Add(new ParsedFile(
                new MediaFile(Path.Combine(sub, "base.jpg"), i + 100, "jpg") { Source = new LocalMediaSource(Path.Combine(sub, "base.jpg")) },
                date, "FileName"));
        }
        var result = new AnalysisResult(_src, DateTimeOffset.Now, parsed, []);
        var plan = new ArchivePlanner(ClassificationLevel.Day).Plan(result, _out);

        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);
        Assert.Equal(1, r.Succeeded);
        Assert.Equal(3, r.Skipped);
        Assert.Equal(0, r.Failed);
        var dir = Path.Combine(_out, "2024", "07", "08");
        Assert.Single(Directory.GetFiles(dir));
    }

    

    
    private sealed class TruncatedSource : IMediaSource
    {
        public string Identifier => "fake://truncated.jpg";
        public string DisplayName => "truncated.jpg";
        public long Length => 100; 
        public DateTimeOffset? ModifiedTime => null;
        public Stream OpenRead() => new MemoryStream(new byte[10], writable: false); 
        public void Delete() { }
    }

    [Fact]
    public async Task 写入自证大小不一致计入失败()
    {
        var date = new DateTimeOffset(2024, 1, 15, 0, 0, 0, TimeSpan.Zero);
        var parsed = new ParsedFile(
            new MediaFile("fake://truncated.jpg", 100, "jpg") { Source = new TruncatedSource() },
            date, "FileName");
        var plan = new ArchivePlanner(ClassificationLevel.Day)
            .Plan(new AnalysisResult(_src, DateTimeOffset.Now, [parsed], []), _out);

        var r = await Run(plan, FileOperation.Copy, ExistAction.Skip, fixMtime: false);

        Assert.Equal(1, r.Failed);
        Assert.DoesNotContain(Directory.GetFiles(Path.Combine(_out, "2024", "01", "15")), f => f.EndsWith(".jpg", StringComparison.Ordinal));
        Assert.Empty(Directory.GetFiles(_out, "*.mo-tmp", SearchOption.AllDirectories));
        Assert.Contains(r.Errors, e => e.Contains("大小校验失败"));
    }

    [Fact]
    public async Task 重名保留同批原名_不同文件各自从一开始()
    {
        var date = new DateTimeOffset(2024, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var dir = Path.Combine(_out, "2024", "01", "15");
        WriteFile(Path.Combine(dir, "a.jpg"), "old-a");
        WriteFile(Path.Combine(dir, "b.jpg"), "old-b");
        WriteFile(Path.Combine(dir, "a.jpg.mo-tmp"), "unrelated");
        WriteFile(Path.Combine(_src, "a.jpg"), "new-a");
        WriteFile(Path.Combine(_src, "a_1.jpg"), "reserved");
        WriteFile(Path.Combine(_src, "b.jpg"), "new-b");
        var plan = Plan(("a.jpg", date), ("a_1.jpg", date), ("b.jpg", date));

        var result = await Run(plan, FileOperation.Copy, ExistAction.Rename, false);

        Assert.Equal(3, result.Succeeded);
        Assert.Equal(2, result.Renamed);
        Assert.Equal("reserved", File.ReadAllText(Path.Combine(dir, "a_1.jpg")));
        Assert.Equal("new-a", File.ReadAllText(Path.Combine(dir, "a_2.jpg")));
        Assert.Equal("new-b", File.ReadAllText(Path.Combine(dir, "b_1.jpg")));
        Assert.Equal("unrelated", File.ReadAllText(Path.Combine(dir, "a.jpg.mo-tmp")));
    }

    [Fact]
    public async Task 移动时禁止覆盖后删除自身()
    {
        var date = new DateTimeOffset(2024, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var source = WriteFile(Path.Combine(_src, "2024", "01", "15", "a.jpg"), "original");
        var plan = Plan((Path.GetRelativePath(_src, source), date));
        using var target = new LocalFileStorage(_src);

        var result = await new FileOperator(target, FileOperation.Move, ExistAction.Overwrite, false).ExecuteAsync(plan);

        Assert.Equal(1, result.Failed);
        Assert.Equal(0, result.Overwritten);
        Assert.Equal("original", File.ReadAllText(source));
    }

    [Fact]
    public async Task 拒绝覆盖时提交不能替换已有文件()
    {
        using var target = new LocalFileStorage(_out);
        var path = WriteFile(Path.Combine(_out, "final"), "original");
        WriteFile(Path.Combine(_out, "temp"), "replacement");
        await Assert.ThrowsAnyAsync<IOException>(() => target.MoveAsync("temp", "final", overwrite: false));
        Assert.Equal("original", File.ReadAllText(path));
    }

    [Fact]
    public async Task 网络目标不得执行移动()
    {
        var source = WriteFile(Path.Combine(_src, "a.jpg"), "original");
        var plan = Plan(("a.jpg", DateTimeOffset.Now));
        using var target = new SmbFileStorage(@"\\nas\photos", "u", "p");
        var executor = new FileOperator(target, FileOperation.Move, ExistAction.Skip, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(plan));
        Assert.Equal("original", File.ReadAllText(source));
    }
}
