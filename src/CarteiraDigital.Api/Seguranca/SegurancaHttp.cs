using System.Threading.RateLimiting;
using CarteiraDigital.Api.Configuracao;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CarteiraDigital.Api.Seguranca;

public static class PoliticasRateLimit
{
    public const string Autenticacao = "autenticacao";

    public static IServiceCollection AddRateLimitCarteira(this IServiceCollection services, RateLimitOpcoes opcoes)
    {
        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Login e cadastro: poucas tentativas por minuto por IP (atrapalha força bruta e enumeração).
            o.AddPolicy(Autenticacao, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ChaveIp(ctx),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = opcoes.LoginPorMinutoPorIp,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

            // Limite geral por conta logada (ou por IP, se anônimo).
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ctx.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? ChaveIp(ctx),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = opcoes.RequisicoesPorMinuto,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });
    }

    private static string ChaveIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
}

public static class CabecalhosSeguranca
{
    public static IApplicationBuilder UseCabecalhosSeguranca(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "DENY";
            h["Referrer-Policy"] = "no-referrer";

            // A API só devolve JSON: nada de scripts, frames ou cache de dados bancários.
            // A página do Scalar (só em desenvolvimento) precisa carregar scripts, por isso fica de fora.
            if (!ctx.Request.Path.StartsWithSegments("/scalar"))
            {
                h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                h.CacheControl = "no-store";
            }

            await next();
        });
}
