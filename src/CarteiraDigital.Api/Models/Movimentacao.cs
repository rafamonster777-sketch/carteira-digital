namespace CarteiraDigital.Api.Models;

public enum TipoMovimentacao
{
    Deposito,
    Saque,
    TransferenciaEnviada,
    TransferenciaRecebida
}

public class Movimentacao
{
    public Guid Id { get; set; }

    public Guid ContaId { get; set; }
    public Conta? Conta { get; set; }

    public TipoMovimentacao Tipo { get; set; }
    public decimal Valor { get; set; }
    public decimal SaldoApos { get; set; }

    // Preenchido quando a movimentação faz parte de uma transferência.
    public Guid? TransferenciaId { get; set; }

    public DateTime CriadaEm { get; set; }

    public bool EhSaida => Tipo is TipoMovimentacao.Saque or TipoMovimentacao.TransferenciaEnviada;
}
