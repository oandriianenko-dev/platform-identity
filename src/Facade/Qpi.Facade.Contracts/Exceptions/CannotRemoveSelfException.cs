namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>A member tried to remove their own membership → 403. Members can't leave on their own (F-004).</summary>
public sealed class CannotRemoveSelfException() : Exception("You can't remove yourself from a tenant.");
