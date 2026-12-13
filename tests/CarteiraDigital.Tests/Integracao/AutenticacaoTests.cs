using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CarteiraDigital.Tests.Integracao;

[Collection(ColecaoBanco.Nome)]
public class AutenticacaoTests(CarteiraApiFactory api)
{
    [Fact]
    public async Task Cadastro_e_login_dao_acesso_a_propria_conta_com_cpf_mascarado()
    {
        var u = await api.CriarUsuarioAsync();

        var conta = await u.Client.GetFromJsonAsync<ContaResponse>("/api/conta");

        Assert.Equal(u.Email, conta!.Email);
        Assert.Equal(0m, conta.Saldo);
        Assert.StartsWith("***.", conta.Cpf);
        Assert.DoesNotContain(u.Cpf, conta.Cpf);
    }

    [Theory]
    [InlineData("GET", "/api/conta")]
    [InlineData("GET", "/api/conta/extrato")]
    [InlineData("POST", "/api/transferencias")]
    public async Task Sem_token_retorna_401(string metodo, string rota)
    {
        var resposta = await api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Token_adulterado_retorna_401()
    {
        var u = await api.CriarUsuarioAsync();
        var partes = u.Token.Split('.');
        var assinaturaTrocada = partes[2][..^2] + (partes[2][^2..] == "AA" ? "BB" : "AA");

        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", $"{partes[0]}.{partes[1]}.{assinaturaTrocada}");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conta")).StatusCode);
    }

    [Fact]
    public async Task Token_com_alg_none_retorna_401()
    {
        var u = await api.CriarUsuarioAsync();
        var payload = u.Token.Split('.')[1];
        var cabecalhoNone = Convert.ToBase64String("{\"alg\":\"none\",\"typ\":\"JWT\"}"u8.ToArray())
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"{cabecalhoNone}.{payload}.");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/conta")).StatusCode);
    }

    [Fact]
    public async Task Saldo_enviado_no_cadastro_e_ignorado()
    {
        var client = api.CreateClient();
        var email = $"esperto-{Guid.NewGuid():N}@exemplo.com";
        var resposta = await client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            titular = "Espertinho", cpf = GeradorCpf.Novo(), email, senha = "SenhaForte!2026", saldo = 1_000_000
        });

        var conta = await resposta.Content.ReadFromJsonAsync<ContaResponse>();
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal(0m, conta!.Saldo);
    }

    [Fact]
    public async Task Cpf_ou_email_repetido_retorna_409()
    {
        var u = await api.CriarUsuarioAsync();
        var client = api.CreateClient();

        var mesmoCpf = await client.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Outra Pessoa", u.Cpf, $"outro-{Guid.NewGuid():N}@exemplo.com", "SenhaForte!2026"));
        var mesmoEmail = await client.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Outra Pessoa", GeradorCpf.Novo(), u.Email.ToUpperInvariant(), "SenhaForte!2026"));

        Assert.Equal(HttpStatusCode.Conflict, mesmoCpf.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, mesmoEmail.StatusCode);
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("")]
    public async Task Senha_fraca_retorna_400(string senha)
    {
        var resposta = await api.CreateClient().PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Pessoa Teste", GeradorCpf.Novo(), $"x-{Guid.NewGuid():N}@exemplo.com", senha));
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Email_inexistente_e_senha_errada_tem_a_mesma_resposta()
    {
        var u = await api.CriarUsuarioAsync();
        var client = api.CreateClient();

        var inexistente = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ninguem@exemplo.com", "qualquercoisa"));
        var senhaErrada = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(u.Email, "senha-errada"));

        Assert.Equal(HttpStatusCode.Unauthorized, inexistente.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, senhaErrada.StatusCode);
        Assert.Equal(await inexistente.Content.ReadAsStringAsync(), await senhaErrada.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_ate_a_senha_certa()
    {
        var u = await api.CriarUsuarioAsync();
        var client = api.CreateClient();

        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(u.Email, "senha-errada"));

        var comSenhaCerta = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(u.Email, u.Senha));
        Assert.Equal(HttpStatusCode.Unauthorized, comSenhaCerta.StatusCode);
    }

    [Fact]
    public async Task Troca_de_email_exige_senha_atual_e_versao_atual()
    {
        var u = await api.CriarUsuarioAsync();
        var conta = await u.Client.GetFromJsonAsync<ContaResponse>("/api/conta");
        var novo = $"novo-{Guid.NewGuid():N}@exemplo.com";

        var senhaErrada = await u.Client.PutAsJsonAsync("/api/conta/email", new AtualizarEmailRequest(novo, "errada", conta!.Versao));
        Assert.Equal(HttpStatusCode.Forbidden, senhaErrada.StatusCode);

        // A tentativa errada fica registrada na conta, então a versão muda: busca de novo.
        conta = await u.Client.GetFromJsonAsync<ContaResponse>("/api/conta");
        var ok = await u.Client.PutAsJsonAsync("/api/conta/email", new AtualizarEmailRequest(novo, u.Senha, conta.Versao));
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        // Mesma versão de novo: a conta já mudou, então dá conflito.
        var versaoVelha = await u.Client.PutAsJsonAsync("/api/conta/email",
            new AtualizarEmailRequest($"outro-{Guid.NewGuid():N}@exemplo.com", u.Senha, conta.Versao));
        Assert.Equal(HttpStatusCode.Conflict, versaoVelha.StatusCode);
    }

    [Fact]
    public async Task Senha_errada_na_troca_de_email_conta_para_o_bloqueio()
    {
        var u = await api.CriarUsuarioAsync();
        var conta = await u.Client.GetFromJsonAsync<ContaResponse>("/api/conta");

        for (var i = 0; i < 5; i++)
            await u.Client.PutAsJsonAsync("/api/conta/email",
                new AtualizarEmailRequest($"x-{Guid.NewGuid():N}@exemplo.com", "chute-errado", conta!.Versao));

        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(u.Email, u.Senha));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Resposta_tem_cabecalhos_de_seguranca()
    {
        var u = await api.CriarUsuarioAsync();
        var resposta = await u.Client.GetAsync("/api/conta");

        Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", resposta.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("no-store", resposta.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task Auditoria_registra_eventos_e_nao_aceita_alteracao()
    {
        await api.CriarUsuarioAsync();

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.True(await db.EventosAuditoria.AnyAsync());
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE eventos_auditoria SET \"Detalhes\" = 'apagado'"));
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("DELETE FROM eventos_auditoria"));
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("TRUNCATE eventos_auditoria"));
    }
}

[Collection(ColecaoBanco.Nome)]
public class RateLimitTests(CarteiraApiFactory banco)
{
    [Fact]
    public async Task Muitas_tentativas_de_login_retornam_429()
    {
        _ = banco; // garante que o banco foi preparado
        await using var api = new RateLimitApiFactory();
        var client = api.CreateClient();

        var status = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            status.Add((await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("a@exemplo.com", "x"))).StatusCode);

        Assert.Contains(HttpStatusCode.TooManyRequests, status);
    }
}
