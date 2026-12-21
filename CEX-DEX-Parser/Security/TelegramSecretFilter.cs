using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Cryptography;
using System.Text;

namespace CEX_DEX_Parser.Security
{
    // SEC-05: checks X-Telegram-Bot-Api-Secret-Token as an authorization filter,
    // which runs before model binding, so unauthenticated bodies are never deserialized.
    public sealed class TelegramSecretFilter : IAuthorizationFilter
    {
        public const string SecretHeader = "X-Telegram-Bot-Api-Secret-Token";

        // SHA-256 of the configured secret; null = not configured, which fails closed
        private readonly byte[]? _expectedHash;

        public TelegramSecretFilter(IConfiguration config)
        {
            var secret = config["Telegram:WebhookSecret"];
            _expectedHash = string.IsNullOrEmpty(secret) ? null : Hash(secret);
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            if (!IsAuthorized(context.HttpContext.Request))
                context.Result = new UnauthorizedResult();
        }

        private bool IsAuthorized(HttpRequest request)
        {
            if (_expectedHash is null)
                return false;

            var values = request.Headers[SecretHeader];
            if (values.Count != 1 || string.IsNullOrEmpty(values[0]))
                return false;

            // Hashing first gives equal-length inputs, so the comparison time
            // doesn't reveal the secret's length or how many leading bytes matched
            return CryptographicOperations.FixedTimeEquals(Hash(values[0]!), _expectedHash);
        }

        private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    }
}
