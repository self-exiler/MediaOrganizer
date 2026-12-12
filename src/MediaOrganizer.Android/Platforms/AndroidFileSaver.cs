using Android.Content;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;





public sealed class AndroidFileSaver : IFileSaver
{
    public async Task SaveTextAsync(string suggestedName, string content)
    {
        if (MainActivity.Instance is not { } activity) return;
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.SetType("text/plain");
        intent.AddCategory(Intent.CategoryOpenable);
        intent.PutExtra(Intent.ExtraTitle, suggestedName);

        var data = await activity.StartForResultAsync(intent, RequestCodes.CreateDocument);
        var uri = data?.Data;
        if (uri is null) return;

        await using var stream = global::Android.App.Application.Context.ContentResolver?.OpenOutputStream(uri)
                                  ?? throw new IOException("无法打开输出流");
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(content);
    }

    public Task ShareTextAsync(string title, string content)
    {
        if (MainActivity.Instance is not { } activity) return Task.CompletedTask;
        var send = new Intent(Intent.ActionSend);
        send.SetType("text/plain");
        send.PutExtra(Intent.ExtraSubject, title);
        send.PutExtra(Intent.ExtraText, content);
        activity.StartActivity(Intent.CreateChooser(send, title));
        return Task.CompletedTask;
    }
}
