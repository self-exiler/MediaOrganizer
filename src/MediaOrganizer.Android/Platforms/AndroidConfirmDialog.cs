using Android.App;
using Android.Content;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;


public sealed class AndroidConfirmDialog : IConfirmDialog
{
    public Task<bool> ConfirmAsync(string title, string message)
    {
        var activity = MainActivity.Instance;
        if (activity is null) return Task.FromResult(false);

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        activity.RunOnUiThread(() =>
        {
            try
            {
                
                var builder = new AlertDialog.Builder(activity);
                builder.SetTitle(title);
                builder.SetMessage(message);
                builder.SetPositiveButton("确定", (_, _) => tcs.TrySetResult(true));
                builder.SetNegativeButton("取消", (_, _) => tcs.TrySetResult(false));
                builder.SetOnCancelListener(new CancelListener(() => tcs.TrySetResult(false)));
                builder.Show();
            }
            catch (Exception)
            {
                
                tcs.TrySetResult(false);
            }
        });
        return tcs.Task;
    }

    private sealed class CancelListener(Action onCanceled) : Java.Lang.Object, IDialogInterfaceOnCancelListener
    {
        public void OnCancel(IDialogInterface? dialog) => onCanceled();
    }
}
