using System.ComponentModel.DataAnnotations;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Validation;

namespace CarteiraDigital.Api.Dtos;

// DTO de entrada para abrir conta. Continua SEM Saldo (mass assignment, OWASP API #3).
public record CriarContaRequest(
    [Required(ErrorMessage = "O nome do titular é obrigatório.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 100 caracteres.")]
    string Titular,

    [Required(ErrorMessage = "O CPF é obrigatório.")]
    [CpfValido]
    string Cpf,

    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    [StringLength(150)]
    string Email
);

public record DepositoRequest(
    [Range(typeof(decimal), "0.01", "50000", ErrorMessage = "O valor deve estar entre R$ 0,01 e R$ 50.000,00.")]
    decimal Valor
);

public record SaqueRequest(
    [Range(typeof(decimal), "0.01", "5000", ErrorMessage = "O saque deve estar entre R$ 0,01 e R$ 5.000,00.")]
    decimal Valor
);

public record AtualizarEmailRequest(
    [Required, EmailAddress(ErrorMessage = "E-mail inválido."), StringLength(150)]
    string Email,

    // A versão que o cliente recebeu no GET. Prova que ele está editando a versão mais nova.
    uint Versao
);

// O que a API devolve. O CPF vai mascarado. Versao vai junto para permitir edição segura.
public record ContaResponse(Guid Id, string Titular, string Cpf, string Email, decimal Saldo, DateTime CriadaEm, uint Versao)
{
    public static ContaResponse De(Conta c) =>
        new(c.Id, c.Titular, Validation.Cpf.Mascarar(c.Cpf), c.Email, c.Saldo, c.CriadaEm, c.Versao);
}

public record SaldoResponse(Guid ContaId, decimal Saldo);

public record MovimentacaoResponse(Guid Id, string Tipo, decimal Valor, decimal SaldoApos, DateTime CriadaEm)
{
    public static MovimentacaoResponse De(Movimentacao m) =>
        new(m.Id, m.Tipo.ToString(), m.Valor, m.SaldoApos, m.CriadaEm);
}
