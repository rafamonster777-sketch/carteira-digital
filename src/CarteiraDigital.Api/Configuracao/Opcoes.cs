using System.ComponentModel.DataAnnotations;

namespace CarteiraDigital.Api.Configuracao;

public class JwtOpcoes
{
    public const string Secao = "Jwt";

    [Required] public string Emissor { get; set; } = "carteira-digital";
    [Required] public string Audiencia { get; set; } = "carteira-digital-api";

    // Chave HMAC. Mínimo de 32 bytes. Em produção vem de variável de ambiente (Jwt__Chave).
    [Required, MinLength(32)] public string Chave { get; set; } = string.Empty;

    [Range(1, 1440)] public int MinutosValidade { get; set; } = 30;
}

public class LimitesOpcoes
{
    public const string Secao = "Limites";

    // Soma máxima de saques + transferências enviadas em 24 horas.
    [Range(typeof(decimal), "1", "1000000")] public decimal SaidaMaximaEm24h { get; set; } = 10_000m;

    [Range(1, 100)] public int TentativasLoginAntesDoBloqueio { get; set; } = 5;
    [Range(1, 1440)] public int MinutosBloqueioLogin { get; set; } = 15;
}

public class RateLimitOpcoes
{
    public const string Secao = "RateLimit";

    [Range(1, 100_000)] public int LoginPorMinutoPorIp { get; set; } = 10;
    [Range(1, 100_000)] public int RequisicoesPorMinuto { get; set; } = 120;
}
