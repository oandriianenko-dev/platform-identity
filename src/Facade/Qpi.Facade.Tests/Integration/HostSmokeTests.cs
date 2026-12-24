using System.Net;
using Qpi.Tests.Common;

namespace Qpi.Facade.Tests.Integration;

public sealed class HostSmokeTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Unknown_route_is_401_without_a_token_because_authentication_is_required_by_default()
    {
        await using var api = new QpiApiFactory(postgres);

        var response = await api.CreateAnonymousClient().GetAsync("/api/v1/does-not-exist", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unknown_route_is_404_with_a_valid_token()
    {
        await using var api = new QpiApiFactory(postgres);

        var response = await api.CreateClientFor(Guid.CreateVersion7()).GetAsync("/api/v1/does-not-exist", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
