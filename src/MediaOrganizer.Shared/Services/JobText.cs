using MediaOrganizer.Core.Execution;

namespace MediaOrganizer.Shared.Services;




public static class JobText
{
    public static string DescribeExecution(FileOperationResult result)
        => $"执行完成：成功 {result.Succeeded}，跳过 {result.Skipped}，覆盖 {result.Overwritten}，重命名 {result.Renamed}，失败 {result.Failed}";
}
