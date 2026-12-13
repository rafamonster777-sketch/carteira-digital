using System.Net;
using System.Net.Http.Json;
using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Tests.Infra;

namespace CarteiraDigital.Tests.Integracao;

[Collection(ColecaoBanco.Nome)]
public class TransferenciaTests(CarteiraApiFactory api)
{
    private static Task<HttpResponseMessage> Transferir(Usuario u, string chaveDestino, decimal valor, string? chave = null)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Post, "/api/transferencias")
        {
            Content = JsonContent.Create(new TransferenciaRequest(chaveDestino, valor))
        };
        requisicao.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString("N"));
        return u.Client.SendAsync(requisicao);
    }

    [Fact]
    public async Task Transferencia_por_cpf_move_o_dinheiro_e_aparece_nos_dois_extratos()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 500m);
        var b = await api.CriarUsuarioAsync();

        var resposta = await Transferir(a, FormatarCpf(b.Cpf), 200m);
        var dados = await resposta.Content.ReadFromJsonAsync<TransferenciaResponse>();

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.StartsWith("***.", dados!.DestinoCpf);
        Assert.Equal(300m, await a.SaldoAsync());
        Assert.Equal(200m, await b.SaldoAsync());

        var extratoB = await b.Client.GetFromJsonAsync<List<MovimentacaoResponse>>("/api/conta/extrato");
        Assert.Equal("TransferenciaRecebida", extratoB![0].Tipo);
        Assert.Equal(dados.Id, extratoB[0].TransferenciaId);
    }

    [Fact]
    public async Task Transferencia_por_email_funciona()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 100m);
        var b = await api.CriarUsuarioAsync();

        var resposta = await Transferir(a, b.Email.ToUpperInvariant(), 10m);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal(10m, await b.SaldoAsync());
    }

    [Fact]
    public async Task Mesma_idempotency_key_nao_transfere_duas_vezes()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 500m);
        var b = await api.CriarUsuarioAsync();
        var chave = Guid.NewGuid().ToString("N");

        var primeira = await Transferir(a, b.Cpf, 100m, chave);
        var segunda = await Transferir(a, b.Cpf, 100m, chave);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal((await primeira.Content.ReadFromJsonAsync<TransferenciaResponse>())!.Id,
                     (await segunda.Content.ReadFromJsonAsync<TransferenciaResponse>())!.Id);
        Assert.Equal(400m, await a.SaldoAsync());
        Assert.Equal(100m, await b.SaldoAsync());
    }

    [Fact]
    public async Task Mesma_chave_enviada_em_paralelo_transfere_uma_vez()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 500m);
        var b = await api.CriarUsuarioAsync();
        var chave = Guid.NewGuid().ToString("N");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Transferir(a, b.Cpf, 100m, chave)));

        Assert.All(respostas, r => Assert.True(r.IsSuccessStatusCode));
        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(400m, await a.SaldoAsync());
    }

    [Fact]
    public async Task Mesma_chave_com_outro_valor_retorna_422()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 500m);
        var b = await api.CriarUsuarioAsync();
        var chave = Guid.NewGuid().ToString("N");

        await Transferir(a, b.Cpf, 100m, chave);
        var outroValor = await Transferir(a, b.Cpf, 300m, chave);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, outroValor.StatusCode);
        Assert.Equal(400m, await a.SaldoAsync());
    }

    [Fact]
    public async Task Sem_idempotency_key_retorna_400()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 100m);
        var b = await api.CriarUsuarioAsync();

        var resposta = await a.Client.PostAsJsonAsync("/api/transferencias", new TransferenciaRequest(b.Cpf, 10m));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Para_si_mesmo_ou_chave_inexistente_retorna_422()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 100m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Transferir(a, a.Cpf, 10m)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Transferir(a, "ninguem@exemplo.com", 10m)).StatusCode);
        Assert.Equal(100m, await a.SaldoAsync());
    }

    [Fact]
    public async Task Saldo_insuficiente_retorna_422_e_nao_mexe_em_nada()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 50m);
        var b = await api.CriarUsuarioAsync();

        var resposta = await Transferir(a, b.Cpf, 50.01m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(50m, await a.SaldoAsync());
        Assert.Equal(0m, await b.SaldoAsync());
    }

    [Fact]
    public async Task Transferencias_cruzadas_simultaneas_nao_travam_e_nao_criam_dinheiro()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 1_000m);
        var b = await api.CriarUsuarioAsync(depositoInicial: 1_000m);

        var tarefas = Enumerable.Range(0, 20).Select(i => i % 2 == 0
            ? Transferir(a, b.Cpf, 10m)
            : Transferir(b, a.Cpf, 10m));
        var respostas = await Task.WhenAll(tarefas);

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(2_000m, await a.SaldoAsync() + await b.SaldoAsync());
        Assert.Equal(1_000m, await a.SaldoAsync());
    }

    [Fact]
    public async Task Transferencias_contam_no_limite_de_24h()
    {
        var a = await api.CriarUsuarioAsync(depositoInicial: 20_000m);
        var b = await api.CriarUsuarioAsync();

        Assert.Equal(HttpStatusCode.Created, (await Transferir(a, b.Cpf, 5_000m)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await a.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(5_000m))).StatusCode);

        var acima = await Transferir(a, b.Cpf, 1m);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, acima.StatusCode);
    }

    private static string FormatarCpf(string c) => $"{c[..3]}.{c[3..6]}.{c[6..9]}-{c[9..]}";
}
