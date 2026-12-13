namespace CarteiraDigital.Api.Models;

public enum TipoMovimentacao
{
    Deposito,
    Saque
}

// Cada depósito ou saque vira uma linha. É o extrato e também a trilha de auditoria:
// se o saldo um dia estiver errado, dá pra refazer a conta somando as movimentações.
public class Movimentacao
{
    public Guid Id { get; set; }

    // Chave estrangeira: aponta para contas.id
    public Guid ContaId { get; set; }
    public Conta? Conta { get; set; }

    public TipoMovimentacao Tipo { get; set; }
    public decimal Valor { get; set; }

    // Saldo logo depois desta movimentação. Ajuda muito a conferir o extrato.
    public decimal SaldoApos { get; set; }

    public DateTime CriadaEm { get; set; }
}
