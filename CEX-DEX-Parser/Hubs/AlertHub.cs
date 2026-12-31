using CEX_DEX_Parser.Mappers;
using CEX_DEX_Parser.Services;
using Microsoft.AspNetCore.SignalR;

namespace CEX_DEX_Parser.Hubs
{
    public class AlertHub(PriceCache cache) : Hub
    {
        // Runs on every connect and reconnect, so a client never waits for the next scan to see prices
        public override async Task OnConnectedAsync()
        {
            var all = cache.All;
            if (all.Count > 0)
                await Clients.Caller.SendAsync("PricesUpdated", all.Select(PriceComparisonMapper.ToDto).ToList());

            await base.OnConnectedAsync();
        }
    }
}