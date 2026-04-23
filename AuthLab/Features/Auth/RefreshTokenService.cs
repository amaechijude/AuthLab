using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Features.ApiResponseFactory;
using Microsoft.EntityFrameworkCore;

namespace AuthLab.Features.Auth;

public sealed class RefreshTokenService(AppDbContext context, TokenGenerator tokenGenerator)
{
    private const int MaxActiveTokensPerUser = 5;

    public async Task<ApiResponse<LoginResponse>> RefreshTokenAsync(
        string incomingToken,
        CancellationToken ct
    )
    {
        var refreshToken = await context
            .RefreshTokens.AsNoTracking()
            .Where(rt => rt.Value == incomingToken)
            .Select(s => new
            {
                s.Id,
                s.UserId,
                s.ExpiresOn,
            })
            .FirstOrDefaultAsync(ct);

        if (refreshToken is null)
            return ApiResponse<LoginResponse>.Forbidden("You have to login.");

        if (DateTimeOffset.UtcNow > refreshToken.ExpiresOn)
        {
            await DeleteRefreshTokenAsync(refreshToken.Id, ct);
            return ApiResponse<LoginResponse>.Forbidden("Session expired. Please login again.");
        }

        var userRoles = await context
            .Users.AsNoTracking()
            .Where(u => u.Id == refreshToken.UserId)
            .Select(u => new { Exists = true, Roles = u.Roles.Select(r => r.Name).ToList() })
            .FirstOrDefaultAsync(ct);

        if (userRoles is null)
            return ApiResponse<LoginResponse>.BadRequest("Account does not exist.");

        // Rotate: delete the consumed token
        await DeleteRefreshTokenAsync(refreshToken.Id, ct);

        // Enforce cap: remove oldest tokens if over the limit
        await EnforceTokenLimitAsync(refreshToken.UserId, ct);

        var newRefreshToken = RefreshToken.Create(refreshToken.UserId);
        context.RefreshTokens.Add(newRefreshToken);

        await context.SaveChangesAsync(ct);

        var accessToken = tokenGenerator.GenerateToken(
            new TokenGeneratorRequest(newRefreshToken.UserId, [.. userRoles.Roles])
        );

        return ApiResponse<LoginResponse>.Success(
            new LoginResponse(accessToken, newRefreshToken.Value)
        );
    }

    private async Task DeleteRefreshTokenAsync(Guid id, CancellationToken ct)
    {
        await context.RefreshTokens.Where(rt => rt.Id == id).ExecuteDeleteAsync(ct);
    }

    private async Task EnforceTokenLimitAsync(Guid userId, CancellationToken ct)
    {
        // Fetch IDs of tokens beyond the cap, oldest first
        var excessTokenIds = await context
            .RefreshTokens.Where(rt => rt.UserId == userId)
            .OrderBy(rt => rt.ExpiresOn)
            .Select(rt => rt.Id)
            .ToListAsync(ct);

        if (excessTokenIds.Count < MaxActiveTokensPerUser)
            return;

        var toDelete = excessTokenIds
            .Take(excessTokenIds.Count - MaxActiveTokensPerUser + 1)
            .ToList();

        await context.RefreshTokens.Where(rt => toDelete.Contains(rt.Id)).ExecuteDeleteAsync(ct);
    }
}
