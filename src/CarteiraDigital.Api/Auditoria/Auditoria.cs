using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Models;

namespace CarteiraDigital.Api.Auditoria;

public interface IAuditoria
{
    Task RegistrarAsync(TipoEventoAuditoria tipo, Guid? contaId, string? detalhes = null);
}

// Grava em um DbContext separado, fora da transação da operação.
// Assim uma tentativa recusada (limite, saldo) também fica registrada mesmo com rollback.
public class AuditoriaService : IAuditoria
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHttpContextAccessor _http;
    private readonly TimeProvider _relogio;
    private readonly ILogger<AuditoriaService> _log;

    public AuditoriaService(IServiceScopeFactory scopes, IHttpContextAccessor http, TimeProvider relogio, ILogger<AuditoriaService> log)
    {
        _scopes = scopes;
        _http = http;
        _relogio = relogio;
        _log = log;
    }

    public async Task RegistrarAsync(TipoEventoAuditoria tipo, Guid? contaId, string? detalhes = null)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.EventosAuditoria.Add(new EventoAuditoria
        {
            Tipo = tipo,
            ContaId = contaId,
            Detalhes = detalhes is { Length: > 500 } ? detalhes[..500] : detalhes,
            Ip = _http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            CriadoEm = _relogio.GetUtcNow().UtcDateTime
        });

        await db.SaveChangesAsync();
        _log.LogInformation("Auditoria {Tipo} conta={ContaId}", tipo, contaId);
    }
}
