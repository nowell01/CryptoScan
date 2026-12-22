using System.Net;
using CEX_DEX_Parser.Services;

namespace CEX_DEX_Parser.Watchdog.Alerts;

public interface IWatchdogNotifier
{
    /// <summary>True only if the message actually went out.</summary>
    Task<bool> SendAsync(string text, CancellationToken ct);
    Task<bool> SendFileAsync(string caption, string fileName, string content, CancellationToken ct);
}

public sealed class TelegramWatchdogNotifier(
    ITelegramNotifier telegram, IConfiguration cfg, ILogger<TelegramWatchdogNotifier> logger) : IWatchdogNotifier
{
    public async Task<bool> SendAsync(string text, CancellationToken ct)
    {
        var chatId = cfg["Watchdog:AlertChatId"];
        if (string.IsNullOrWhiteSpace(chatId))
        {
            logger.LogWarning("Watchdog:AlertChatId not set; alert not sent:\n{Text}", text);
            return false;
        }

        // TelegramNotifier sends with ParseMode.Html. Our text is plain, so encode all of it:
        // a token symbol containing '&' or '<' would otherwise break the message (same rule as SEC-05).
        return await telegram.SendDirectAsync(chatId, WebUtility.HtmlEncode(text), ct);
    }

    public async Task<bool> SendFileAsync(string caption, string fileName, string content, CancellationToken ct)
    {
        var chatId = cfg["Watchdog:AlertChatId"];
        if (string.IsNullOrWhiteSpace(chatId))
        {
            logger.LogWarning("Watchdog:AlertChatId not set; {FileName} not sent", fileName);
            return false;
        }
        return await telegram.SendDirectFileAsync(chatId, WebUtility.HtmlEncode(caption), fileName, content, ct);
    }
}