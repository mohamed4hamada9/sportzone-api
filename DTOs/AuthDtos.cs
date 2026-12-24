namespace SportZone.Api.DTOs;

public record RegisterRequest(string FullName, string Email, string Password, string? Phone = null);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, int UserId, string FullName, string Email, string Role, string? Phone = null);