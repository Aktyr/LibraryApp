using BlazorWeb.Client.Resources;
using LibApp.Core.Resources;
using Microsoft.Extensions.Localization;

namespace BlazorWeb.Client.Services;

public class ConfirmService(IStringLocalizer<SharedResources> localizer) : IConfirmService
{
    private TaskCompletionSource<bool>? _tcs;

    public event Action? OnChange;

    public bool IsVisible => _tcs is not null && !_tcs.Task.IsCompleted;
    public string CurrentTitle { get; private set; } = "";
    public string CurrentMessage { get; private set; } = "";
    public string CurrentConfirmText { get; private set; } = "";
    public string CurrentCancelText { get; private set; } = "";
    public bool CurrentRequiresWord { get; private set; }
    public string CurrentWord { get; private set; } = "";
    public string CurrentButtonClass => CurrentRequiresWord ? "danger" : "primary";

    public Task<bool> AskAsync(
        string message,
        string? title = null,
        string? confirmText = null,
        string? cancelText = null,
        bool requireConfirmationWord = false,
        string? confirmationWord = null)
    {
        // Если предыдущий диалог ещё не закрыт — считаем, что пользователь отменил его.
        _tcs?.TrySetResult(false);

        CurrentTitle = title ?? localizer[nameof(SharedResourceKeys.Confirm_Title)];
        CurrentMessage = message;
        CurrentConfirmText = confirmText ?? localizer[nameof(SharedResourceKeys.Common_OK)];
        CurrentCancelText = cancelText ?? localizer[nameof(SharedResourceKeys.Common_Cancel)];
        CurrentRequiresWord = requireConfirmationWord;
        CurrentWord = string.IsNullOrWhiteSpace(confirmationWord) ? localizer[nameof(SharedResourceKeys.Confirm_Word)] : confirmationWord.Trim();

        _tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        OnChange?.Invoke();
        return _tcs.Task;
    }

    public void Confirm()
    {
        _tcs?.TrySetResult(true);
        OnChange?.Invoke();
    }

    public void Cancel()
    {
        _tcs?.TrySetResult(false);
        OnChange?.Invoke();
    }
}
