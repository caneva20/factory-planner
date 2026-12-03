namespace FactoryPlanner.UI.Services;

/// <summary>The stored choices behind automatic app updates.</summary>
public interface IAppUpdatePreferences {
    bool InstallAppUpdatesAutomatically { get; set; }

    /// <summary>Set when the user restarts into a manual update, so the next start can offer automatic updates.</summary>
    bool AutoUpdateOfferPending { get; set; }

    /// <summary>Set once the user has answered the offer. The offer never returns after that.</summary>
    bool AutoUpdateOfferAnswered { get; set; }
}
