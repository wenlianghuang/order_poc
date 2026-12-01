using System.Net;
using System.Text.Json;

namespace ShipmentService.Api.Tests.Support;

internal static class HttpProblemAssertions
{
    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.Clone();
    }

    public static async Task AssertValidationErrorAsync(
        HttpResponseMessage response,
        string field,
        string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("One or more validation errors occurred.", body.GetProperty("title").GetString());
        Assert.Equal(message, Assert.Single(body.GetProperty("errors").GetProperty(field).EnumerateArray()).GetString());
    }

    public static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode statusCode,
        string title,
        string? detail = null)
    {
        Assert.Equal(statusCode, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(title, body.GetProperty("title").GetString());
        if (detail is not null)
            Assert.Equal(detail, body.GetProperty("detail").GetString());
    }
}
