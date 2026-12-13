using System.Security.Claims;
using System.Text;
using CarteiraDigital.Api.Configuracao;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CarteiraDigital.Api.Seguranca;

public record TokenGerado(string Token, DateTime ExpiraEm);

public class TokenService
{
    private readonly JwtOpcoes _opcoes;
    private readonly TimeProvider _relogio;

    public TokenService(IOptions<JwtOpcoes> opcoes, TimeProvider relogio)
    {
        _opcoes = opcoes.Value;
        _relogio = relogio;
    }

    public TokenGerado Gerar(Guid contaId)
    {
        var agora = _relogio.GetUtcNow().UtcDateTime;
        var expira = agora.AddMinutes(_opcoes.MinutosValidade);

        var descritor = new SecurityTokenDescriptor
        {
            Issuer = _opcoes.Emissor,
            Audience = _opcoes.Audiencia,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = expira,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, contaId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            }),
            SigningCredentials = new SigningCredentials(ChaveDeAssinatura(_opcoes), SecurityAlgorithms.HmacSha256)
        };

        return new TokenGerado(new JsonWebTokenHandler().CreateToken(descritor), expira);
    }

    public static SymmetricSecurityKey ChaveDeAssinatura(JwtOpcoes opcoes) =>
        new(Encoding.UTF8.GetBytes(opcoes.Chave));
}

public static class ClaimsPrincipalExtensions
{
    // O id da conta vem só do token assinado, nunca da URL ou do corpo (evita BOLA/IDOR).
    public static Guid ContaId(this ClaimsPrincipal usuario) =>
        Guid.Parse(usuario.FindFirstValue(JwtRegisteredClaimNames.Sub)
                   ?? throw new InvalidOperationException("Token sem claim sub."));
}
