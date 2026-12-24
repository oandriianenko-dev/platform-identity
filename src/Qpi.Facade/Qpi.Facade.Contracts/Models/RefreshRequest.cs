using System.ComponentModel.DataAnnotations;

namespace Qpi.Facade.Contracts.Models;

/// <summary>Body of <c>POST /api/v1/auth/refresh</c>.</summary>
/// <param name="RefreshToken">The refresh token from the last login or refresh. Required.</param>
public sealed record RefreshRequest([Required] string RefreshToken);
