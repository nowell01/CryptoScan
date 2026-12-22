using CEX_DEX_Parser.Services.Storage;
using System.Collections.Concurrent;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Services
{
    public interface ITelegramNotifier
    {
        Task SendAsync(string message, string key = "", CancellationToken ct = default);
        Task SendWelcomeMessageAsync(string message, string chatId, CancellationToken ct = default);
        Task<bool> SendDirectAsync(string chatId, string message, CancellationToken ct = default);
        Task<bool> SendDirectFileAsync(string chatId, string caption, string fileName, string content, CancellationToken ct = default);
    }

    public class TelegramNotifier : ITelegramNotifier
    {
        // null when Telegram:BotToken is empty: the API keeps running and Telegram sends are skipped
        private readonly ITelegramBotClient? _bot;
        private readonly IChatIdStore _store;
        private readonly ILogger<TelegramNotifier> _logger;
        private readonly ConcurrentDictionary<string, DateTime> _lastSent = new();
        private readonly TimeSpan _cooldown = TimeSpan.FromMinutes(4);

        public TelegramNotifier(IConfiguration config, IChatIdStore store, ILogger<TelegramNotifier> logger)
        {
            _logger = logger;
            _store = store;

            // SEC-05 — appsettings.json ships "BotToken": "", which used to crash on first use
            var token = config["Telegram:BotToken"];
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("Telegram:BotToken is not configured; Telegram alerts are disabled.");
                return;
            }

            _bot = new TelegramBotClient(token);
        }

        public bool IsEnabled => _bot is not null;

        public async Task SendAsync(string message, string key = "", CancellationToken ct = default)
        {
            if (!IsEnabled)
                return;

            try
            {
                if (!string.IsNullOrEmpty(key))
                {
                    var now = DateTime.UtcNow;
                    if (_lastSent.TryGetValue(key, out var last) && now - last < _cooldown)
                    {
                        _logger.LogInformation("Telegram alert suppressed by cooldown for key: {Key}", key);
                        return;
                    }
                    _lastSent[key] = now;
                }

                // Broadcast to all subscribers who sent /start
                var chatIds = await _store.GetAllAsync();

                if (chatIds.Count == 0)
                {
                    _logger.LogWarning("No Telegram subscribers yet - no messages sent.");
                    return;
                }

                foreach (var chatId in chatIds)
                {
                    try
                    {
                        await SendToChatAsync(chatId, message, ct);
                    }
                    catch (Exception ex) when (IsChatGone(ex))
                    {
                        // SEC-05 — the user blocked the bot or deleted the chat; stop sending to it
                        await PruneAsync(chatId, ct);
                    }
                    catch (Exception ex)
                    {
                        // One bad chat ID shouldn't stop others from receiving
                        _logger.LogWarning(ex, "Failed to send to chat {ChatId}", chatId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Telegram broadcast failed");
            }
        }

        public async Task SendWelcomeMessageAsync(string message, string chatId, CancellationToken ct = default)
        {
            if (!IsEnabled)
                return;

            try
            {
                await SendToChatAsync(chatId, message, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Log to warn, but don't throw - we don't want to block the subscription process if the welcome message fails
                _logger.LogWarning(ex, "Failed to send welcome message to chat {ChatId}", chatId);
            }
        }

        public async Task<bool> SendDirectAsync(string chatId, string message, CancellationToken ct = default)
        {
            if (!IsEnabled)
                return false;

            await SendToChatAsync(chatId, message, ct);
            return true;
        }

        public async Task<bool> SendDirectFileAsync(string chatId, string caption, string fileName, string content, CancellationToken ct = default)
        {
            if (!IsEnabled)
                return false;

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
            await _bot!.SendDocument(chatId: chatId, document: InputFile.FromStream(stream, fileName),
                caption: caption, parseMode: ParseMode.Html, cancellationToken: ct);
            return true;
        }

        // The one place that talks to Telegram; tests override it
        protected virtual Task SendToChatAsync(string chatId, string text, CancellationToken ct) =>
            _bot!.SendMessage(chatId: chatId, text: text, parseMode: ParseMode.Html, cancellationToken: ct);

        // 403 Forbidden = "bot was blocked by the user" / "user is deactivated" / "bot was kicked"
        public static bool IsChatGone(Exception ex) => ex is ApiRequestException { ErrorCode: 403 };

        private async Task PruneAsync(string chatId, CancellationToken ct)
        {
            try
            {
                if (await _store.RemoveAsync(chatId, ct))
                    _logger.LogInformation("Removed Telegram subscriber {ChatId}: bot was blocked", chatId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to remove blocked Telegram subscriber {ChatId}", chatId);
            }
        }
    }
}
