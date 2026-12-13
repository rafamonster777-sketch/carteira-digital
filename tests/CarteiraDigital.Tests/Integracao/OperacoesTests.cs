using System.Net;
using System.Net.Http.Json;
using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Tests.Infra;

namespace CarteiraDigital.Tests.Integracao;

[Collection(ColecaoBanco.Nome)]
public class OperacoesTests(CarteiraApiFactory api)
{
    [Fact]
    public async Task Deposito_e_saque_atualizam_saldo_e_extrato()
    {
        var u = await api.CriarUsuarioAsync(depositoInicial: 300m);

        var saque = await u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(120.50m));
        Assert.Equal(HttpStatusCode.OK, saque.StatusCode);
        Assert.Equal(179.50m, await u.SaldoAsync());

        var extrato = await u.Client.GetFromJsonAsync<List<MovimentacaoResponse>>("/api/conta/extrato");
        Assert.Equal(["Saque", "Deposito"], extrato!.Select(m => m.Tipo));
        Assert.Equal(179.50m, extrato[0].SaldoApos);
    }

    [Fact]
    public async Task Valor_com_mais_de_duas_casas_retorna_400()
    {
        var u = await api.CriarUsuarioAsync();
        var resposta = await u.Client.PostAsJsonAsync("/api/conta/depositos", new { valor = 10.005m });
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Saque_maior_que_saldo_retorna_422()
    {
        var u = await api.CriarUsuarioAsync(depositoInicial: 50m);
        var resposta = await u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(50.01m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(50m, await u.SaldoAsync());
    }

    [Fact]
    public async Task Dez_saques_simultaneos_com_saldo_para_um_so_aprovam_um()
    {
        var u = await api.CriarUsuarioAsync(depositoInicial: 100m);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(100m))));

        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(9, respostas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(0m, await u.SaldoAsync());
    }

    [Fact]
    public async Task Limite_de_saida_em_24h_bloqueia_saque_extra()
    {
        var u = await api.CriarUsuarioAsync(depositoInicial: 20_000m);

        Assert.Equal(HttpStatusCode.OK, (await u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(5_000m))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(5_000m))).StatusCode);

        var acimaDoLimite = await u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(0.01m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, acimaDoLimite.StatusCode);
        Assert.Equal(10_000m, await u.SaldoAsync());
    }

    [Fact]
    public async Task Limite_de_24h_nao_e_furado_por_saques_simultaneos()
    {
        var u = await api.CriarUsuarioAsync(depositoInicial: 20_000m);

        // 3 saques de 4.000 ao mesmo tempo: só 2 cabem no limite de 10.000.
        var respostas = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => u.Client.PostAsJsonAsync("/api/conta/saques", new SaqueRequest(4_000m))));

        Assert.Equal(2, respostas.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(12_000m, await u.SaldoAsync());
    }

    [Fact]
    public async Task Extrato_limita_tamanho_da_pagina()
    {
        var u = await api.CriarUsuarioAsync();
        var resposta = await u.Client.GetAsync("/api/conta/extrato?pagina=-5&tamanho=1000000");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
