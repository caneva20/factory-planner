using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using System;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class RepositoryRowViewModel : ViewModelBase {
    private readonly Action<string> _remove;

    public RepositoryRowViewModel(RepositoryListing listing, Action<string> remove) {
        _remove = remove;
        Location = listing.Location;
        Title = listing.Name ?? listing.Location;
        HasError = !listing.IsReachable;
        Error = listing.Error ?? string.Empty;
        Summary = $"Offers {listing.Offerings.Count} game {(listing.Offerings.Count == 1 ? "variant" : "variants")}";
    }

    public string Location { get; }
    public string Title { get; }
    public string Summary { get; }
    public string Error { get; }
    public bool HasError { get; }
    public bool IsReachable => !HasError;

    [RelayCommand]
    private void Remove() => _remove(Location);
}
