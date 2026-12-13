using CarteiraDigital.Api.Servicos;
using CarteiraDigital.Api.Validation;

namespace CarteiraDigital.Tests.Unidade;

public class CpfTests
{
    [Theory]
    [InlineData("529.982.247-25")]
    [InlineData("52998224725")]
    [InlineData("390.533.447-05")]
    public void Aceita_cpf_valido(string cpf) => Assert.True(Cpf.EhValido(cpf));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("111.111.111-11")]
    [InlineData("529.982.247-26")]
    [InlineData("1234567890")]
    [InlineData("abc")]
    public void Recusa_cpf_invalido(string? cpf) => Assert.False(Cpf.EhValido(cpf));

    [Fact]
    public void Mascara_esconde_inicio_e_digitos() =>
        Assert.Equal("***.982.247-**", Cpf.Mascarar("52998224725"));

    [Fact]
    public void Limpar_remove_pontuacao() =>
        Assert.Equal("52998224725", Cpf.Limpar("529.982.247-25"));
}

public class CentavosTests
{
    private readonly CentavosAttribute _attr = new();

    [Theory]
    [InlineData("10")]
    [InlineData("10.5")]
    [InlineData("10.55")]
    public void Aceita_ate_duas_casas(string valor) => Assert.True(_attr.IsValid(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("10.555")]
    [InlineData("0.001")]
    public void Recusa_mais_de_duas_casas(string valor) => Assert.False(_attr.IsValid(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture)));
}

public class ChavePixTests
{
    [Fact]
    public void Cpf_com_pontuacao_vira_so_digitos() =>
        Assert.Equal("52998224725", TransferenciaService.NormalizarChavePix(" 529.982.247-25 "));

    [Fact]
    public void Email_vira_minusculo() =>
        Assert.Equal("fulano@exemplo.com", TransferenciaService.NormalizarChavePix("Fulano@Exemplo.COM"));
}
