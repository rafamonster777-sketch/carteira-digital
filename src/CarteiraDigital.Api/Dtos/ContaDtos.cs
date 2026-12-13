using System.ComponentModel.DataAnnotations;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Validation;

namespace CarteiraDigital.Api.Dtos;

// ---- Autenticação ----

// Sem campo Saldo: a conta sempre nasce zerada (mass assignment, OWASP API #3).
public record CadastroRequest(
    [Required(ErrorMessage = "O nome do titular é obrigatório.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 100 caracteres.")]
    string Titular,

    [Required(ErrorMessage = "O CPF é obrigatório.")]
    [StringLength(14)]
    [CpfValido]
    string Cpf,

    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    [StringLength(150)]
    string Email,

    // Máximo de 128 para ninguém mandar uma senha gigante e travar o servidor no hash.
    [Required(ErrorMessage = "A senha é obrigatória.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "A senha deve ter entre 8 e 128 caracteres.")]
    string Senha
);

public record LoginRequest(
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(128)] string Senha
);

public record TokenResponse(string Token, DateTime ExpiraEm);

// ---- Conta ----

public record DepositoRequest(
    [Range(typeof(decimal), "0.01", "50000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "O valor deve estar entre R$ 0,01 e R$ 50.000,00.")]
    [Centavos]
    decimal Valor
);

public record SaqueRequest(
    [Range(typeof(decimal), "0.01", "5000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "O saque deve estar entre R$ 0,01 e R$ 5.000,00.")]
    [Centavos]
    decimal Valor
);

public record AtualizarEmailRequest(
    [Required, EmailAddress(ErrorMessage = "E-mail inválido."), StringLength(150)]
    string Email,

    // Pedir a senha de novo impede que um token roubado sirva para tomar a conta trocando o e-mail.
    [Required, StringLength(128)]
    string SenhaAtual,

    uint Versao
);

public record ContaResponse(Guid Id, string Titular, string Cpf, string Email, decimal Saldo, DateTime CriadaEm, uint Versao)
{
    public static ContaResponse De(Conta c) =>
        new(c.Id, c.Titular, Validation.Cpf.Mascarar(c.Cpf), c.Email, c.Saldo, c.CriadaEm, c.Versao);
}

public record SaldoResponse(decimal Saldo);

public record MovimentacaoResponse(Guid Id, string Tipo, decimal Valor, decimal SaldoApos, Guid? TransferenciaId, DateTime CriadaEm)
{
    public static MovimentacaoResponse De(Movimentacao m) =>
        new(m.Id, m.Tipo.ToString(), m.Valor, m.SaldoApos, m.TransferenciaId, m.CriadaEm);
}

// ---- Transferência ----

public record TransferenciaRequest(
    // Chave Pix do destino: CPF ou e-mail.
    [Required(ErrorMessage = "A chave Pix do destino é obrigatória.")]
    [StringLength(150)]
    string ChaveDestino,

    [Range(typeof(decimal), "0.01", "5000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "A transferência deve estar entre R$ 0,01 e R$ 5.000,00.")]
    [Centavos]
    decimal Valor
);

public record TransferenciaResponse(Guid Id, decimal Valor, string DestinoTitular, string DestinoCpf, DateTime CriadaEm);
