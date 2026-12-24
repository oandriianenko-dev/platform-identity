using System.ComponentModel.DataAnnotations;

namespace Qpi.Facade.Contracts.Models;

/// <summary>Body of <c>POST /api/v1/auth/login</c>.</summary>
/// <param name="Email">The account's email (letter case ignored). Required.</param>
/// <param name="Password">The account's password. Required.</param>
public sealed record LoginRequest([Required] string Email, [Required] string Password);
