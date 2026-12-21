namespace CEX_DEX_Parser.Security
{
    // SEC-04 (API side): safe error responses, HSTS and security headers on every API response.
    public static class ApiHardening
    {
        // Values every API response carries. The API only serves JSON and a SignalR hub,
        // so nothing here needs to be framed, sniffed or sent with a referrer.
        public static readonly IReadOnlyDictionary<string, string> SecurityHeaders = new Dictionary<string, string>
        {
            ["X-Content-Type-Options"] = "nosniff",
            ["X-Frame-Options"] = "DENY",
            ["Referrer-Policy"] = "no-referrer",
        };

        public static IServiceCollection AddApiHardening(this IServiceCollection services)
        {
            // RFC 7807 bodies for unhandled exceptions: status, title and traceId, never a stack trace
            services.AddProblemDetails();

            services.AddHsts(o =>
            {
                o.MaxAge = TimeSpan.FromDays(365);
                o.IncludeSubDomains = false;   // only api.cryptoscan.tech itself; no preload until it has been live a while
                o.Preload = false;
            });

            return services;
        }

        // Call right after UseForwardedHeaders, so Request.IsHttps reflects X-Forwarded-Proto from the ACA ingress
        public static WebApplication UseApiHardening(this WebApplication app)
        {
            // First, so the headers are also on error responses written by the exception handler
            app.Use(static (context, next) =>
            {
                context.Response.OnStarting(static state =>
                {
                    ApplySecurityHeaders(((HttpContext)state).Response.Headers);
                    return Task.CompletedTask;
                }, context);
                return next(context);
            });

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler();   // writes ProblemDetails via AddProblemDetails
                app.UseHsts();               // only sent on HTTPS requests, never on localhost
            }

            return app;
        }

        public static void ApplySecurityHeaders(IHeaderDictionary headers)
        {
            foreach (var (name, value) in SecurityHeaders)
                headers.TryAdd(name, value);   // an endpoint that sets its own value keeps it
        }
    }
}
