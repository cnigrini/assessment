using System.Text.Json;

namespace Annuities.Infrastructure.Messaging;

// Messages are JSON with camelCase names, the same as the API.
public static class MessageJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
