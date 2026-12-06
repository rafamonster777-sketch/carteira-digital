using System.ComponentModel.DataAnnotations;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Validation;

namespace CarteiraDigital.Api.Dtos;

// DTO de entrada para abrir conta. Repare: NÃO tem Saldo.
// Se o cliente pudesse mandar "saldo": 1000000, seria dinheiro de graça.
// Isso se chama mass assignment e é uma falha real (OWASP API #3).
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
    // Range com decimal: mínimo 1 centavo, máximo 50 mil por depósito.
    // Limite é regra de negócio E de segurança (reduz o estrago de uma fraude).
    [Range(typeof(decimal), "0.01", "50000", ErrorMessage = "O valor deve estar entre R$ 0,01 e R$ 50.000,00.")]
    decimal Valor
);

// O que a API devolve. O CPF vai mascarado.
public record ContaResponse(Guid Id, string Titular, string Cpf, string Email, decimal Saldo, DateTime CriadaEm)
{
    public static ContaResponse De(Conta c) =>
        new(c.Id, c.Titular, Validation.Cpf.Mascarar(c.Cpf), c.Email, c.Saldo, c.CriadaEm);
}

public record SaldoResponse(Guid ContaId, decimal Saldo);
