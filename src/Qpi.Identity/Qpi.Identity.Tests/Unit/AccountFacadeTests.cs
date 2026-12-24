using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Services;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Exceptions;
using Qpi.Identity.Contracts.Models;
using Qpi.Identity.Tests.Fakes;

namespace Qpi.Identity.Tests.Unit;

/// <summary>F-001 facade: request/parameter mapping and translating module exceptions into facade exceptions.</summary>
public sealed class AccountFacadeTests
{
    private static readonly SignUpRequest Request = new("user@example.com", "correct horse battery", "Tenant Brand One");

    private readonly FakeTenantNameService _tenantNames = new();
    private readonly FakeSignUpService _signUp = new();

    private AccountFacade Facade => new(_tenantNames, _signUp);

    [Fact]
    public async Task Maps_the_request_to_parameters_and_the_result_to_the_response()
    {
        var userId = Guid.CreateVersion7();
        _signUp.Result = () => new SignUpResult(userId);

        var response = await Facade.SignUpAsync(Request, TestContext.Current.CancellationToken);

        response.ShouldBe(new SignUpResponse(userId));
        _signUp.Received.ShouldBe(new SignUpParameters("user@example.com", "correct horse battery", "Tenant Brand One"));
    }

    [Fact]
    public async Task Taken_tenant_name_throws_TenantNameTaken_before_the_user_is_created()
    {
        _tenantNames.TakenNames[Request.TenantName] = true;

        await Should.ThrowAsync<TenantNameTakenException>(() => Facade.SignUpAsync(Request, TestContext.Current.CancellationToken));

        _signUp.Received.ShouldBeNull();
    }

    [Fact]
    public async Task Invalid_tenant_name_throws_a_validation_error_for_the_tenant_name_before_the_user_is_created()
    {
        _tenantNames.InvalidNames[Request.TenantName] = true;

        var ex = await Should.ThrowAsync<ValidationFailedException>(() => Facade.SignUpAsync(Request, TestContext.Current.CancellationToken));

        ex.Errors.Keys.ShouldBe(["TenantName"]);
        _signUp.Received.ShouldBeNull();
    }

    [Fact]
    public async Task Module_validation_errors_become_one_validation_error_per_field()
    {
        _signUp.Result = () => throw new SignUpValidationException(["Email is not a valid email address."], ["Password must be at least 12 characters long."]);

        var ex = await Should.ThrowAsync<ValidationFailedException>(() => Facade.SignUpAsync(Request, TestContext.Current.CancellationToken));

        ex.Errors["Email"].ShouldBe(["Email is not a valid email address."]);
        ex.Errors["Password"].ShouldBe(["Password must be at least 12 characters long."]);
    }

    [Fact]
    public async Task Fields_without_errors_are_left_out()
    {
        _signUp.Result = () => throw new SignUpValidationException([], ["Password must be at least 12 characters long."]);

        var ex = await Should.ThrowAsync<ValidationFailedException>(() => Facade.SignUpAsync(Request, TestContext.Current.CancellationToken));

        ex.Errors.Keys.ShouldBe(["Password"]);
    }

    [Fact]
    public async Task Email_already_registered_becomes_EmailTaken()
    {
        _signUp.Result = () => throw new EmailAlreadyRegisteredException();

        await Should.ThrowAsync<EmailTakenException>(() => Facade.SignUpAsync(Request, TestContext.Current.CancellationToken));
    }

    private sealed class FakeSignUpService : ISignUpService
    {
        public Func<SignUpResult> Result { get; set; } = () => new SignUpResult(Guid.CreateVersion7());
        public SignUpParameters? Received { get; private set; }

        public Task<SignUpResult> SignUpAsync(SignUpParameters parameters, CancellationToken ct)
        {
            Received = parameters;
            return Task.FromResult(Result());
        }
    }
}
