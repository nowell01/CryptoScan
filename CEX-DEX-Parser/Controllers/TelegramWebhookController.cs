using CEX_DEX_Parser.Security;
using CEX_DEX_Parser.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Controllers
{
    [ApiController]
    [Route("api/telegram")]
    [EnableRateLimiting("webhook")]
    public class TelegramWebhookController : ControllerBase
    {
        // Telegram updates for a /start or /stop are a few KB; anything far bigger isn't from Telegram
        public const int MaxBodyBytes = 64 * 1024;

        private readonly IChatIdStore _store;
        private readonly ITelegramNotifier _telegram;
        private readonly ILogger<TelegramWebhookController> _logger;

        public TelegramWebhookController(
            IChatIdStore store,
            ITelegramNotifier telegram,
            ILogger<TelegramWebhookController> logger)
        {
            _store = store;
            _telegram = telegram;
            _logger = logger;
        }

        // SEC-05 — the secret header is checked by TelegramSecretFilter before the body is read
        [HttpPost("webhook")]
        [TypeFilter(typeof(TelegramSecretFilter))]
        [RequestSizeLimit(MaxBodyBytes)]
        public async Task<IActionResult> HandleUpdate([FromBody] Update update, CancellationToken ct)
        {
            var text = update.Message?.Text?.Trim();
            if (update.Type != UpdateType.Message || string.IsNullOrEmpty(text))
                return Ok();

            // Matches "/start", "/start payload" (deep link), "/start@YourBot" (groups); same for /stop
            var command = text.Split(' ', 2)[0].Split('@')[0];
            var chatId = update.Message!.Chat.Id.ToString();

            try
            {
                switch (command)
                {
                    case "/start":
                        await HandleStartAsync(chatId, ct);
                        break;
                    case "/stop":
                        await HandleStopAsync(chatId, ct);
                        break;
                }
            }
            catch (Exception ex)
            {
                // Still return 200 so Telegram doesn't retry the same update forever
                _logger.LogError(ex, "Failed to process {Command} for {ChatId}", command, chatId);
            }

            return Ok();
        }

        private async Task HandleStartAsync(string chatId, CancellationToken ct)
        {
            var isNew = await _store.AddAsync(chatId, ct);

            var message = isNew
                ? "Welcome to the <b>CryptoScan Alert Bot</b>!\n\n" +
                  "You have successfully subscribed to alerts.\n" +
                  "Once the arbitrage detector notices a spread opportunity, you'll receive an alert!\n\n" +
                  "Send /stop at any time to unsubscribe."
                : "You're already subscribed to CryptoScan alerts.";

            await _telegram.SendWelcomeMessageAsync(message: message, chatId: chatId, ct: ct);

            if (isNew)
                _logger.LogInformation("New subscriber: {ChatId}", chatId);
        }

        private async Task HandleStopAsync(string chatId, CancellationToken ct)
        {
            var removed = await _store.RemoveAsync(chatId, ct);

            var message = removed
                ? "You've unsubscribed from CryptoScan alerts. Send /start to subscribe again."
                : "You weren't subscribed. Send /start to get CryptoScan alerts.";

            await _telegram.SendWelcomeMessageAsync(message: message, chatId: chatId, ct: ct);

            if (removed)
                _logger.LogInformation("Subscriber left: {ChatId}", chatId);
        }
    }
}
