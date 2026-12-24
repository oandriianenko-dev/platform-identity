using System.ComponentModel.DataAnnotations;

namespace Qpi.Facade.Contracts.Models;

/// <summary>Body of <c>POST /api/v1/auth/logout</c>.</summary>
/// <param name="RefreshToken">The refresh token to revoke. Required.</param>
public sealed record LogoutRequest([Required] string RefreshToken);
