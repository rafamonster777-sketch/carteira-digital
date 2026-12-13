namespace CarteiraDigital.Api.Models;

public class Transferencia
{
    public Guid Id { get; set; }

    public Guid ContaOrigemId { get; set; }
    public Guid ContaDestinoId { get; set; }

    public decimal Valor { get; set; }

    // Chave enviada pelo cliente no header Idempotency-Key.
    // Única por conta de origem: repetir a mesma requisição não gera outra transferência.
    public string ChaveIdempotencia { get; set; } = string.Empty;

    // SHA-256 do corpo da requisição. Mesma chave com corpo diferente é recusada.
    public string HashRequisicao { get; set; } = string.Empty;

    public DateTime CriadaEm { get; set; }
}
