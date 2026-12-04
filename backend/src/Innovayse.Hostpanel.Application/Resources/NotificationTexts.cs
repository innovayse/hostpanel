namespace Innovayse.Hostpanel.Application.Resources;

/// <summary>
/// Marker type naming the resource set that holds the short texts sent to notification channels, one per event kind
/// (the resource name is the kind, for example <c>invoice.paid</c>), in <c>NotificationTexts.resx</c> and its
/// per-language siblings. Read through <c>NotificationTextRenderer</c> in the language each channel is set to; it is never
/// instantiated. The type's full name is the resource base name, so it moves only together with the files.
/// </summary>
public sealed class NotificationTexts
{
    /// <summary>Prevents an instance; the type only names the resource set.</summary>
    private NotificationTexts()
    {
    }
}
