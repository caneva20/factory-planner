using Avalonia.Media;
using System.Collections.Generic;

namespace FactoryPlanner.UI;

internal static class EditorIconRegistry {
    private const string FallbackIcon = "M12,2A10,10 0 1,0 12,22A10,10 0 1,0 12,2M11,7H13V9H11V7M11,11H13V17H11V11Z";

    private static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string> {
        [PlusKey] = "M11,4H13V11H20V13H13V20H11V13H4V11H11Z",
        ["machine"] = "M5,4H19V8H21V20H3V8H5V4M7,6V9H17V6H7M6,12V17H10V12H6M13,12V17H18V12H13Z",
        ["furnace"] = "M7,2H17L19,7V20A2,2 0 0,1 17,22H7A2,2 0 0,1 5,20V7L7,2M9,4L8,7H16L15,4H9M12,10C12,10 8,14 8,17A4,4 0 0,0 16,17C16,14 12,10 12,10Z",
        ["assembler"] = "M9,2H15V5H19A2,2 0 0,1 21,7V18A2,2 0 0,1 19,20H5A2,2 0 0,1 3,18V7A2,2 0 0,1 5,5H9V2M7,9V16H17V9H7M9,11H15V14H9V11Z",
        ["miner"] = "M10,2H14L15,5H19L21,9L18,12L16,9H8L6,12L3,9L5,5H9L10,2M8,14H16L18,22H6L8,14Z",
        ["iron"] = "M7,3H17L21,9L17,21H7L3,9L7,3M8.5,6L6.5,9L9,17H15L17.5,9L15.5,6H8.5Z",
        ["copper"] = "M12,2C8,2 5,5 5,9C5,12 7,14 9,15V18H6V21H18V18H15V15C17,14 19,12 19,9C19,5 16,2 12,2M12,5A4,4 0 0,1 16,9A4,4 0 0,1 12,13A4,4 0 0,1 8,9A4,4 0 0,1 12,5Z",
        ["gear"] = "M12,8A4,4 0 1,0 12,16A4,4 0 1,0 12,8M4.93,4.93L7.05,7.05M16.95,16.95L19.07,19.07M2,12H5M19,12H22M4.93,19.07L7.05,16.95M16.95,7.05L19.07,4.93M12,2V5M12,19V22",
        ["fluid"] = "M12,2C12,2 5,10 5,15A7,7 0 0,0 19,15C19,10 12,2 12,2M9,16C9.5,18 11,19 13,19C15,19 16.5,18 17,16C16,19 14,20 12,20C9.5,20 8,18.5 9,16Z"
    };

    /// <summary>The glyph for the placeholder on a node that has no recipe yet.</summary>
    public const string PlusKey = "+";

    public static Geometry Resolve(string? iconId) {
        var data = iconId != null && Icons.TryGetValue(iconId, out var icon) ? icon : FallbackIcon;
        return StreamGeometry.Parse(data);
    }
}
