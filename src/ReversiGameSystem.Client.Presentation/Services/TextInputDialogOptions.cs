using System;
using System.Threading;
using System.Threading.Tasks;
using ReversiGameSystem.Verification;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Services;

internal sealed class TextInputDialogOptions
{
    private const int DefaultMaximumLength = 128;

    internal TextInputDialogOptions(string titleKey, string messageKey, string labelKey)
    {
        TitleKey = titleKey;
        MessageKey = messageKey;
        LabelKey = labelKey;
    }

    internal string TitleKey { get; }

    internal string MessageKey { get; }

    internal string LabelKey { get; }

    internal string ConfirmButtonKey { get; set; } = "Common_ConfirmButton";

    internal string CancelButtonKey { get; set; } = "Common_CancelButton";

    internal string InitialText { get; set; } = string.Empty;

    internal bool RequireText { get; set; }

    internal CodeKind? CodeKind { get; set; }

    internal int MaximumLength { get; set; } = DefaultMaximumLength;

    internal object[] MessageArguments { get; set; } = Array.Empty<object>();

    internal Func<IssuedVerificationCode?>? ReadIssuedCode { get; set; }

    internal Func<string, CancellationToken, Task<EmailDeliveryStatus>>? ReadEmailDeliveryStatus
    {
        get;
        set;
    }

    internal DateTime EmailDeliveryCheckUntilUtc { get; set; }

    internal EmailDeliveryStatus? LastEmailDeliveryStatus { get; set; }
}
