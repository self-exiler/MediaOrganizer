using Android.App;
using Android.Content;

namespace MediaOrganizer.Android.Platforms;


internal static class AndroidOptionPicker
{
    public static Task<int> PickAsync(string title, IReadOnlyList<string> options, int selectedIndex)
    {
        var activity = MainActivity.Instance;
        if (activity is null || options.Count == 0) return Task.FromResult(-1);

        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        activity.RunOnUiThread(() =>
        {
            try
            {
                
                var builder = new AlertDialog.Builder(activity);
                builder.SetTitle(title);
                builder.SetSingleChoiceItems(options.ToArray(), selectedIndex,
                    (d, e) =>
                    {
                        tcs.TrySetResult(e.Which);
                        ((IDialogInterface)d!).Dismiss();
                    });
                builder.SetNegativeButton("取消", (_, _) => tcs.TrySetResult(-1));
                builder.SetOnCancelListener(new CancelListener(() => tcs.TrySetResult(-1)));
                builder.Show();
            }
            catch (Exception)
            {
                
                tcs.TrySetResult(-1);
            }
        });
        return tcs.Task;
    }

    private sealed class CancelListener(Action onCanceled) : Java.Lang.Object, IDialogInterfaceOnCancelListener
    {
        public void OnCancel(IDialogInterface? dialog) => onCanceled();
    }
}
