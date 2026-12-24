using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Identity.Contracts;
using Qpi.Identity.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests.Integration;

public sealed class UserDirectoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Finds_users_by_email_in_any_letter_case_and_returns_their_emails()
    {
        await using var api = new SignUpApiFactory(postgres);
        var response = await api.SignUpAsync("Someone@Example.com");
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var userId = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("userId").GetGuid();
        var ct = TestContext.Current.CancellationToken;

        await api.WithScopeAsync(async sp =>
        {
            var directory = sp.GetRequiredService<IUserDirectory>();

            (await directory.FindUserIdByEmailAsync(" someone@EXAMPLE.com ", ct)).ShouldBe(userId);
            (await directory.FindUserIdByEmailAsync("nobody@example.com", ct)).ShouldBeNull();

            var emails = await directory.GetEmailsAsync([userId, Guid.CreateVersion7()], ct);
            emails.ShouldBe(new Dictionary<Guid, string> { [userId] = "Someone@Example.com" });
        });
    }
}
