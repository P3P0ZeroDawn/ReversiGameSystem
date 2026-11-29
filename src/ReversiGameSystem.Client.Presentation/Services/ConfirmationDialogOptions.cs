using System;

namespace ReversiGameSystem.Services;

internal sealed class ConfirmationDialogOptions
{
    internal ConfirmationDialogOptions(
        string titleKey,
        string messageKey,
        string confirmButtonKey,
        string cancelButtonKey)
    {
        TitleKey = titleKey;
        MessageKey = messageKey;
        ConfirmButtonKey = confirmButtonKey;
        CancelButtonKey = cancelButtonKey;
    }

    internal string TitleKey { get; }

    internal string MessageKey { get; }

    internal string ConfirmButtonKey { get; }

    internal string CancelButtonKey { get; }

    internal object[] MessageArguments { get; set; } = Array.Empty<object>();
}
