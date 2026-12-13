using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CarteiraDigital.Api.Auditoria;
using CarteiraDigital.Api.Configuracao;
using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CarteiraDigital.Api.Servicos;

public record TransferenciaRealizada(TransferenciaResponse Dados, bool Repetida);

public class TransferenciaService
{
    private readonly AppDbContext _db;
    private readonly IAuditoria _auditoria;
    private readonly LimitesOpcoes _limites;
    private readonly TimeProvider _relogio;

    public TransferenciaService(AppDbContext db, IAuditoria auditoria, IOptions<LimitesOpcoes> limites, TimeProvider relogio)
    {
        _db = db;
        _auditoria = auditoria;
        _limites = limites.Value;
        _relogio = relogio;
    }

    public async Task<Resultado<TransferenciaRealizada>> TransferirAsync(
        Guid origemId, string chaveIdempotencia, string chaveDestino, decimal valor)
    {
        var chavePix = NormalizarChavePix(chaveDestino);
        var hash = CalcularHash(chavePix, valor);

        // 1. A mesma chave já foi usada? Devolve a transferência original sem mexer em saldo.
        var anterior = await BuscarRepetidaAsync(origemId, chaveIdempotencia, hash);
        if (anterior is not null) return anterior.Value;

        // 2. Resolve a chave Pix.
        var destino = await _db.Contas.AsNoTracking()
            .Where(c => c.Cpf == chavePix || c.Email == chavePix)
            .Select(c => new { c.Id, c.Titular, c.Cpf })
            .FirstOrDefaultAsync();

        if (destino is null || destino.Id == origemId)
        {
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.TransferenciaRecusada, origemId, "destino inválido");
            return Falha.DestinoInvalido;
        }

        var agora = _relogio.GetUtcNow().UtcDateTime;

        await using var transacao = await _db.Database.BeginTransactionAsync();

        // 3. Trava as duas contas (na mesma ordem sempre, para não dar deadlock).
        await _db.TravarContasAsync(origemId, destino.Id);

        // Outra requisição com a mesma chave pode ter terminado enquanto esperávamos a trava.
        anterior = await BuscarRepetidaAsync(origemId, chaveIdempotencia, hash);
        if (anterior is not null) return anterior.Value;

        // 4. Antifraude: limite de saída em 24h.
        var saidas = await _db.SaidasUltimas24hAsync(origemId, agora);
        if (saidas + valor > _limites.SaidaMaximaEm24h)
        {
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.LimiteExcedido, origemId, $"transferencia valor={valor:F2}");
            return Falha.LimiteExcedido;
        }

        // 5. Debita só se houver saldo; depois credita.
        var debitou = await _db.Contas
            .Where(c => c.Id == origemId && c.Saldo >= valor)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo - valor));

        if (debitou == 0)
        {
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.TransferenciaRecusada, origemId, "saldo insuficiente");
            return Falha.SaldoInsuficiente;
        }

        await _db.Contas
            .Where(c => c.Id == destino.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo + valor));

        var saldos = await _db.Contas
            .Where(c => c.Id == origemId || c.Id == destino.Id)
            .Select(c => new { c.Id, c.Saldo })
            .ToDictionaryAsync(c => c.Id, c => c.Saldo);

        var transferencia = new Transferencia
        {
            Id = Guid.NewGuid(),
            ContaOrigemId = origemId,
            ContaDestinoId = destino.Id,
            Valor = valor,
            ChaveIdempotencia = chaveIdempotencia,
            HashRequisicao = hash,
            CriadaEm = agora
        };

        _db.Transferencias.Add(transferencia);
        _db.Movimentacoes.Add(new Movimentacao
        {
            Id = Guid.NewGuid(), ContaId = origemId, Tipo = TipoMovimentacao.TransferenciaEnviada,
            Valor = valor, SaldoApos = saldos[origemId], TransferenciaId = transferencia.Id, CriadaEm = agora
        });
        _db.Movimentacoes.Add(new Movimentacao
        {
            Id = Guid.NewGuid(), ContaId = destino.Id, Tipo = TipoMovimentacao.TransferenciaRecebida,
            Valor = valor, SaldoApos = saldos[destino.Id], TransferenciaId = transferencia.Id, CriadaEm = agora
        });

        try
        {
            await _db.SaveChangesAsync();
            await transacao.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.ViolouUnique())
        {
            // Rede de segurança: o índice único pegou uma corrida com a mesma chave.
            await transacao.RollbackAsync();
            _db.ChangeTracker.Clear();
            anterior = await BuscarRepetidaAsync(origemId, chaveIdempotencia, hash);
            if (anterior is not null) return anterior.Value;
            throw;
        }

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.TransferenciaEnviada, origemId,
            $"id={transferencia.Id} valor={valor:F2}");

        return Resultado<TransferenciaRealizada>.Ok(new TransferenciaRealizada(
            new TransferenciaResponse(transferencia.Id, valor, destino.Titular, Cpf.Mascarar(destino.Cpf), agora),
            Repetida: false));
    }

    private async Task<Resultado<TransferenciaRealizada>?> BuscarRepetidaAsync(Guid origemId, string chave, string hash)
    {
        var existente = await _db.Transferencias.AsNoTracking()
            .Where(t => t.ContaOrigemId == origemId && t.ChaveIdempotencia == chave)
            .Join(_db.Contas, t => t.ContaDestinoId, c => c.Id, (t, c) => new { t, c.Titular, c.Cpf })
            .FirstOrDefaultAsync();

        if (existente is null) return null;

        // Mesma chave com outro destino ou valor: provavelmente bug no cliente. Não executa.
        if (existente.t.HashRequisicao != hash) return Falha.ChaveIdempotenciaReutilizada;

        return Resultado<TransferenciaRealizada>.Ok(new TransferenciaRealizada(
            new TransferenciaResponse(existente.t.Id, existente.t.Valor, existente.Titular,
                Cpf.Mascarar(existente.Cpf), existente.t.CriadaEm),
            Repetida: true));
    }

    // CPF vira só dígitos; e-mail vira minúsculo.
    internal static string NormalizarChavePix(string chave)
    {
        var limpa = chave.Trim();
        return Cpf.EhValido(limpa) ? Cpf.Limpar(limpa) : limpa.ToLowerInvariant();
    }

    private static string CalcularHash(string chavePix, decimal valor)
    {
        var texto = $"{chavePix}|{valor.ToString("F2", CultureInfo.InvariantCulture)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
