using UnattendLocal.Localization;

namespace UnattendLocal.Core;

// UI metadata only. Never derive package actions or recommendations from these labels.
public sealed record AppRemovalReview(string Impact, string Recovery, string? Detail = null)
{
    public static AppRemovalReview For(string id, bool storeRemoved) => id switch
    {
        "RemoveStore" => new("system", "extra", "store"),
        "RemoveXboxApps" => new("linked", "extra", "xbox"),
        "RemoveYourPhone" => new("linked", storeRemoved ? "extra" : "storeRoute", "phone"),
        "RemoveOpenSSHClient" or "RemoveXpsViewer" or "RemoveFaxAndScan" or "RemovePowerShellISE"
            => new("system", "optional"),
        "RemoveInternetExplorer" or "RemoveMediaFeatures" or "RemoveWindowsHello" or "RemovePowerShell2"
            or "RemoveNotepadClassic" or "RemoveWindowsMediaPlayer" or "RemoveRdpClient" or "RemoveRecall"
            or "RemoveWindowsTerminal" => new("system", "unknown"),
        "RemoveCamera" or "RemoveOneDrive" or "RemoveOneSync" or "RemoveSpeech" or "RemoveHandwriting"
            or "RemoveGameAssist" or "RemoveBingSearch" or "RemoveFamily" => new("linked", "unknown"),
        "RemoveCalculator" or "RemovePaint" or "RemovePhotos" or "RemoveClock" or "RemoveStickyNotes"
            => new("app", storeRemoved ? "extra" : "storeRoute"),
        _ => new("app", "unknown")
    };

    public string Labels => UiText.Join(" · ", new[] { UiText.Source("v169.apps." + Impact), UiText.Source("v169.apps." + Recovery) });
    public string Help => Detail is null ? Labels : UiText.Join("\n", new[] { Labels, UiText.Source("v169.apps." + Detail) });
}
