using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace Demo_Login_App.Hubs
{
    public class SessionHub : Hub
    {
        public Task Subscribe(string userId)
        {
            return Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(userId));
        }

        public Task Unsubscribe(string userId)
        {
            return Groups.RemoveFromGroupAsync(Context.ConnectionId, GetGroupName(userId));
        }

        public async Task<bool> ValidateSession(string userId)
        {
            var httpContext = Context.GetHttpContext();
            if (httpContext == null) return false;

            var isAuthenticated = httpContext.User.Identity?.IsAuthenticated ?? false;
            if (!isAuthenticated) return false;

            var currentUserId = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return currentUserId == userId;
        }

        private static string GetGroupName(string userId) => $"user-{userId}";
    }
}
