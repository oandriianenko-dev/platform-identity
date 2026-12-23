using System.Net;

namespace Qpi.Tenants.Tests.Support;

internal static class HttpAssertions
{
    /// <summary>Asserts the status code and an RFC 9457 <c>problem+json</c> body.</summary>
    public static void ShouldBeProblem(this HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
