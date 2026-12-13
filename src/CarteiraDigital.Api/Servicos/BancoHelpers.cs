using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CarteiraDigital.Api.Servicos;

internal static class BancoHelpers
{
    // SELECT ... FOR UPDATE: trava as linhas das contas até o fim da transação.
    // O ORDER BY faz duas transferências cruzadas (A->B e B->A) travarem na mesma ordem, sem deadlock.
    public static Task TravarContasAsync(this AppDbContext db, params Guid[] ids) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT \"Id\" FROM contas WHERE \"Id\" = ANY({ids}) ORDER BY \"Id\" FOR UPDATE");

    public static async Task<decimal> SaidasUltimas24hAsync(this AppDbContext db, Guid contaId, DateTime agora)
    {
        var desde = agora.AddHours(-24);
        return await db.Movimentacoes
            .Where(m => m.ContaId == contaId
                        && m.CriadaEm >= desde
                        && (m.Tipo == TipoMovimentacao.Saque || m.Tipo == TipoMovimentacao.TransferenciaEnviada))
            .SumAsync(m => (decimal?)m.Valor) ?? 0m;
    }

    public static bool ViolouUnique(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
