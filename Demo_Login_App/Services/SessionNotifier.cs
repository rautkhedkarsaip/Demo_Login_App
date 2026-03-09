using Microsoft.AspNetCore.SignalR;
using Demo_Login_App.Hubs;
using System.Threading.Tasks;

namespace Demo_Login_App.Services
{
    public class SessionNotifier
    {
        private readonly IHubContext<SessionHub> _hub;

        public SessionNotifier(IHubContext<SessionHub> hub)
        {
            _hub = hub;
        }

        public Task NotifySignOutAsync(string userId)
        {
            var group = $"user-{userId}";
            return _hub.Clients.Group(group).SendAsync("SignOut");
        }
    }
}
