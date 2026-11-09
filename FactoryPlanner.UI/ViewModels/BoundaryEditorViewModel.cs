using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record BoundaryEdit(string ItemId, double? RatePerSecond);

public sealed partial class BoundaryEditorViewModel : ViewModelBase {
    private readonly double _secondsPerUnit;
    private readonly bool _isSupply;
    public IReadOnlyList<DefinitionItemDocument> Items { get; }
    public bool CanChooseItem { get; }
    public string RateLabel { get; }
    public string RatePlaceholder => _isSupply ? "Unlimited" : "0";

    [ObservableProperty] private DefinitionItemDocument? _selectedItem;
    [ObservableProperty] private string _rateText;
    [ObservableProperty] private string? _error;

    public BoundaryEditorViewModel(RecipeCatalog catalog, bool isSupply, string? itemId = null,
        double? ratePerSecond = null) {
        _isSupply = isSupply;
        Items = catalog.Items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        CanChooseItem = itemId == null;
        SelectedItem = Items.FirstOrDefault(item => item.Id == itemId);
        var (seconds, suffix) = catalog.RateUnit switch {
            RateUnit.Second => (1d, "/s"),
            RateUnit.Minute => (60d, "/min"),
            RateUnit.Hour => (3600d, "/h"),
            _ => throw new ArgumentOutOfRangeException(nameof(catalog))
        };
        _secondsPerUnit = seconds;
        RateLabel = $"{(isSupply ? "Maximum supply" : "Target rate")} {suffix}";
        _rateText = ratePerSecond.HasValue
            ? (ratePerSecond.Value * seconds).ToString("G", CultureInfo.CurrentCulture)
            : isSupply ? "" : "0";
    }

    public BoundaryEdit? Validate() {
        Error = null;
        if (SelectedItem == null) {
            Error = "Choose an item.";
            return null;
        }
        if (_isSupply && string.IsNullOrWhiteSpace(RateText))
            return new BoundaryEdit(SelectedItem.Id, null);
        if (!double.TryParse(RateText, NumberStyles.Float, CultureInfo.CurrentCulture, out var rate)
            || !double.IsFinite(rate) || rate < 0) {
            Error = "Enter a non-negative rate.";
            return null;
        }
        return new BoundaryEdit(SelectedItem.Id, rate / _secondsPerUnit);
    }
}
