using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VTS.Data;
using VTS.Models;

namespace VTS.Services;

public interface IMcpTokenService
{
    Task<string> GenerateTokenAsync(ApplicationUser user);
    Task<bool> HasTokenAsync(ApplicationUser user);
    Task RevokeTokenAsync(ApplicationUser user);
    Task<ApplicationUser?> ValidateTokenAsync(string rawToken);
}

public class McpTokenService : IMcpTokenService
{
    public const string LoginProvider = "VtsMcp";
    public const string TokenName = "ApiTokenHash";

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public McpTokenService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<string> GenerateTokenAsync(ApplicationUser user)
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = "vts_" + Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var hash = ComputeSha256Hex(rawToken);
        await _userManager.SetAuthenticationTokenAsync(user, LoginProvider, TokenName, hash);
        return rawToken;
    }

    public async Task<bool> HasTokenAsync(ApplicationUser user)
    {
        var existing = await _userManager.GetAuthenticationTokenAsync(user, LoginProvider, TokenName);
        return !string.IsNullOrEmpty(existing);
    }

    public async Task RevokeTokenAsync(ApplicationUser user)
    {
        await _userManager.RemoveAuthenticationTokenAsync(user, LoginProvider, TokenName);
    }

    public async Task<ApplicationUser?> ValidateTokenAsync(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var hash = ComputeSha256Hex(rawToken.Trim());

        var userId = await _context.UserTokens
            .Where(t =>
                t.LoginProvider == LoginProvider &&
                t.Name == TokenName &&
                t.Value == hash)
            .Select(t => t.UserId)
            .FirstOrDefaultAsync();

        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await _userManager.FindByIdAsync(userId);
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}
