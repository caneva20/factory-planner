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
    public bool IsSupply => _isSupply;
    public bool ShowItemNames { get; }
    public string RateUnitSuffix { get; }
    public IReadOnlyList<double> SnapPoints { get; } = [30, 60, 120, 240, 480, 600];
    public IReadOnlyList<DefinitionItemDocument> FilteredItems => Items
        .Where(item => (CanChooseItem || item.Id == SelectedItem?.Id)
            && item.Name.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase)).ToArray();
    public bool HasNoResults => FilteredItems.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredItems), nameof(HasNoResults))]
    private string _searchText = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    [NotifyPropertyChangedFor(nameof(RateDisplay))]
    private bool _isUnlimited;
    private double _limitedRate;

    public double SliderValue {
        get => Math.Clamp(_limitedRate, 0, 600);
        set => SetRate(value);
    }

    public string? RateDisplay => IsUnlimited ? "∞" : null;

    public bool CanSelect => SelectedItem != null
        && (IsUnlimited || double.TryParse(RateText, NumberStyles.Float, CultureInfo.CurrentCulture, out var rate)
            && double.IsFinite(rate) && rate > 0);

    public void SetRate(double rate) => RateText = rate.ToString("G", CultureInfo.CurrentCulture);

    partial void OnRateTextChanged(string value) {
        IsUnlimited = _isSupply && (string.IsNullOrWhiteSpace(value) || value == "∞");
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var rate)
            && double.IsFinite(rate) && rate >= 0) {
            _limitedRate = rate;
            OnPropertyChanged(nameof(SliderValue));
        }
    }

    partial void OnIsUnlimitedChanged(bool value) {
        if (value) RateText = "∞";
        else if (RateText == "∞") RateText = _limitedRate.ToString("G", CultureInfo.CurrentCulture);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    private DefinitionItemDocument? _selectedItem;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    private string _rateText;
    [ObservableProperty] private string? _error;

    public BoundaryEditorViewModel(RecipeCatalog catalog, bool isSupply, string? itemId = null,
        double? ratePerSecond = null, bool showItemNames = true, bool lockItem = false) {
        _isSupply = isSupply;
        ShowItemNames = showItemNames;
        Items = catalog.Items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        CanChooseItem = !lockItem;
        SelectedItem = Items.FirstOrDefault(item => item.Id == itemId);
        var (seconds, suffix) = catalog.RateUnit switch {
            RateUnit.Second => (1d, "/s"),
            RateUnit.Minute => (60d, "/min"),
            RateUnit.Hour => (3600d, "/h"),
            _ => throw new ArgumentOutOfRangeException(nameof(catalog))
        };
        _secondsPerUnit = seconds;
        RateUnitSuffix = suffix;
        RateLabel = $"{(isSupply ? "Maximum supply" : "Goal rate")} {suffix}";
        _rateText = ratePerSecond.HasValue
            ? (ratePerSecond.Value * seconds).ToString("G", CultureInfo.CurrentCulture)
            : isSupply ? "∞" : "0";
        _limitedRate = ratePerSecond.HasValue ? ratePerSecond.Value * seconds : 0;
        _isUnlimited = isSupply && !ratePerSecond.HasValue;
    }

    public BoundaryEdit? Validate() {
        Error = null;
        if (SelectedItem == null) {
            Error = "Choose an item.";
            return null;
        }
        if (IsUnlimited)
            return new BoundaryEdit(SelectedItem.Id, null);
        if (!double.TryParse(RateText, NumberStyles.Float, CultureInfo.CurrentCulture, out var rate)
            || !double.IsFinite(rate) || rate < 0) {
            Error = "Enter a non-negative rate.";
            return null;
        }
        return new BoundaryEdit(SelectedItem.Id, rate / _secondsPerUnit);
    }
}
