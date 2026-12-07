namespace CED.Web.Client.Services;

public interface ICedSessionStore
{
    Task SaveAsync();
    Task ClearAsync();
}
