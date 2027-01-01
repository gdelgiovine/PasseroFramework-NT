using System.Text.Json;
using System.Text.Json.Serialization;

namespace Passero.Framework.NT.Authentication;

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(JsonSecurityIdentityDocument))]
[JsonSerializable(typeof(AccessControlListDocument))]
internal partial class DevSecurityJson : JsonSerializerContext
{
    internal static DevSecurityJson Compact { get; } = new(new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
    });
    internal static DevSecurityJson Indented { get; } = new(new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true, WriteIndented = true
    });
}
