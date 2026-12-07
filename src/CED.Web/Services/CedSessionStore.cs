using System.Text.Json;
using CED.Web.Client.Services;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace CED.Web.Services;

public sealed class CedSessionStore(
    ProtectedSessionStorage storage,
    CedApiClient api) : ICedSessionStore
{
    private const string StorageKey = "ced.session";

    public async Task SaveAsync()
    {
        var snapshot = api.GetSessionSnapshot();
        if (snapshot is null)
        {
            await ClearAsync();
            return;
        }

        await storage.SetAsync(StorageKey, snapshot);
    }

    public async Task RestoreAsync()
    {
        var stored = await storage.GetAsync<LoginResponseDto>(StorageKey);
        if (!stored.Success || stored.Value is null ||
            stored.Value.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            api.Logout();
            await ClearAsync();
            return;
        }

        api.RestoreSession(stored.Value);

        // Revalidate the restored token before exposing the role workspace.
        await api.GetAsync<JsonElement>("/api/auth/me");
        if (!api.IsAuthenticated)
            await ClearAsync();
    }

    public async Task ClearAsync()
    {
        await storage.DeleteAsync(StorageKey);
    }
}
