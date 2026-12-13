namespace CarteiraDigital.Api.Models;

public enum TipoEventoAuditoria
{
    ContaCriada,
    LoginSucesso,
    LoginFalha,
    ContaBloqueada,
    Deposito,
    Saque,
    TransferenciaEnviada,
    TransferenciaRecusada,
    LimiteExcedido,
    EmailAlterado
}

// Trilha de auditoria: só recebe INSERT. Nunca guarda senha, token ou CPF completo.
public class EventoAuditoria
{
    public long Id { get; set; }
    public Guid? ContaId { get; set; }
    public TipoEventoAuditoria Tipo { get; set; }
    public string? Detalhes { get; set; }
    public string? Ip { get; set; }
    public DateTime CriadoEm { get; set; }
}
