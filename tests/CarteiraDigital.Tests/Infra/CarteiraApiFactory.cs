using System.Net.Http.Headers;
using System.Net.Http.Json;
using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarteiraDigital.Tests.Infra;

// Sobe a API inteira em memória, apontando para um PostgreSQL de verdade (banco carteira_testes).
public class CarteiraApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("CARTEIRA_TESTES_DB")
        ?? "Host=localhost;Port=5432;Database=carteira_testes;Username=postgres;Password=postgres";

    protected virtual int LoginPorMinuto => 100_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting("ConnectionStrings:Carteira", ConnectionString);
        builder.UseSetting("Jwt:Chave", "chave-somente-para-testes-automatizados-0123456789");
        builder.UseSetting("RateLimit:LoginPorMinutoPorIp", LoginPorMinuto.ToString());
        builder.UseSetting("RateLimit:RequisicoesPorMinuto", "100000");
    }

    public virtual async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public new Task DisposeAsync() => base.DisposeAsync().AsTask();

    public async Task<Usuario> CriarUsuarioAsync(decimal depositoInicial = 0m)
    {
        var cpf = GeradorCpf.Novo();
        var email = $"teste-{Guid.NewGuid():N}@exemplo.com";
        const string senha = "SenhaForte!2026";

        var client = CreateClient();
        var cadastro = await client.PostAsJsonAsync("/api/auth/cadastro",
            new CadastroRequest("Pessoa Teste", cpf, email, senha));
        cadastro.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, senha));
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenResponse>())!.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (depositoInicial > 0)
        {
            // Depósito máximo por operação é R$ 50.000.
            for (var restante = depositoInicial; restante > 0; restante -= 50_000m)
                (await client.PostAsJsonAsync("/api/conta/depositos",
                    new DepositoRequest(Math.Min(restante, 50_000m)))).EnsureSuccessStatusCode();
        }

        return new Usuario(client, cpf, email, senha, token);
    }
}

public class RateLimitApiFactory : CarteiraApiFactory
{
    protected override int LoginPorMinuto => 3;

    // O banco já é preparado pela fábrica principal da coleção.
    public override Task InitializeAsync() => Task.CompletedTask;
}

public record Usuario(HttpClient Client, string Cpf, string Email, string Senha, string Token)
{
    public async Task<decimal> SaldoAsync() =>
        (await Client.GetFromJsonAsync<SaldoResponse>("/api/conta/saldo"))!.Saldo;
}

[CollectionDefinition(Nome)]
public class ColecaoBanco : ICollectionFixture<CarteiraApiFactory>
{
    // Todos os testes de integração usam o mesmo banco, então rodam em sequência.
    public const string Nome = "banco";
}

public static class GeradorCpf
{
    public static string Novo()
    {
        var d = new int[11];
        for (var i = 0; i < 9; i++) d[i] = Random.Shared.Next(10);
        if (d.Take(9).Distinct().Count() == 1) d[0] = (d[0] + 1) % 10;
        d[9] = Digito(d, 9);
        d[10] = Digito(d, 10);
        return string.Concat(d);
    }

    private static int Digito(int[] d, int n)
    {
        var soma = 0;
        for (var i = 0; i < n; i++) soma += d[i] * (n + 1 - i);
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }
}
