using System.Security.Cryptography;
using System.Text;
using FactoryPlanner.Definitions;

namespace FactoryPlanner.Persistence;

public static class EmbeddedIcons {
    /// <summary>The file in <c>icons/</c> that stores the icon the definition names by <paramref name="location"/>.</summary>
    public static string FileName(string location, IconFormat format) {
        var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(location)))[..16];

        return $"{key}.{(format == IconFormat.Svg ? "svg" : "png")}";
    }
}
