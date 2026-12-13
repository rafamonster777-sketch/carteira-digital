using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CarteiraDigital.Api.Repositories;

// Repositório com PostgreSQL via EF Core. Repare: NÃO existe mais lock.
// Quem garante as regras agora é o banco (UNIQUE, CHECK, UPDATE atômico, transação).
public class EfContaRepository : IContaRepository
{
    private readonly AppDbContext _db;

    public EfContaRepository(AppDbContext db)
    {
        _db = db;
    }

    // AsNoTracking: só leitura, o EF não precisa vigiar mudanças. Mais rápido.
    public async Task<IReadOnlyList<Conta>> ListarAsync() =>
        await _db.Contas.AsNoTracking().OrderBy(c => c.CriadaEm).ToListAsync();

    public async Task<Conta?> BuscarPorIdAsync(Guid id) =>
        await _db.Contas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);

    public async Task<Conta?> AdicionarAsync(Conta conta)
    {
        conta.Id = Guid.NewGuid();
        conta.Saldo = 0m;               // toda conta nasce zerada, quem decide é o servidor
        conta.CriadaEm = DateTime.UtcNow;

        _db.Contas.Add(conta);          // só marca como "novo" na memória
        try
        {
            await _db.SaveChangesAsync(); // aqui sai o INSERT de verdade
            return conta;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // 23505 = violou UNIQUE. Duas requisições com o mesmo CPF ao mesmo tempo:
            // uma entra, a outra cai aqui. Sem lock nenhum.
            return null;
        }
    }

    public async Task<decimal?> DepositarAsync(Guid contaId, decimal valor)
    {
        // Transação: o UPDATE do saldo e o INSERT da movimentação acontecem juntos
        // ou nenhum acontece. Nunca fica saldo alterado sem extrato (nem o contrário).
        await using var transacao = await _db.Database.BeginTransactionAsync();

        // UPDATE atômico: o banco lê, soma e grava numa operação só.
        // SQL gerado: UPDATE contas SET "Saldo" = "Saldo" + @valor WHERE "Id" = @id
        var linhas = await _db.Contas
            .Where(c => c.Id == contaId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo + valor));

        if (linhas == 0) return null; // conta não existe (a transação é desfeita no dispose)

        var novoSaldo = await _db.Contas.Where(c => c.Id == contaId).Select(c => c.Saldo).SingleAsync();

        _db.Movimentacoes.Add(new Movimentacao
        {
            Id = Guid.NewGuid(),
            ContaId = contaId,
            Tipo = TipoMovimentacao.Deposito,
            Valor = valor,
            SaldoApos = novoSaldo,
            CriadaEm = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await transacao.CommitAsync(); // confirma tudo
        return novoSaldo;
    }

    public async Task<(ResultadoSaque, decimal?)> SacarAsync(Guid contaId, decimal valor)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync();

        // O segredo do saque: a condição "Saldo >= valor" vai DENTRO do UPDATE.
        // Se 10 saques de R$ 100 chegarem juntos numa conta com R$ 100,
        // só 1 encontra saldo suficiente. Os outros 9 atualizam 0 linhas.
        var linhas = await _db.Contas
            .Where(c => c.Id == contaId && c.Saldo >= valor)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo - valor));

        if (linhas == 0)
        {
            var existe = await _db.Contas.AnyAsync(c => c.Id == contaId);
            return (existe ? ResultadoSaque.SaldoInsuficiente : ResultadoSaque.ContaNaoEncontrada, null);
        }

        var novoSaldo = await _db.Contas.Where(c => c.Id == contaId).Select(c => c.Saldo).SingleAsync();

        _db.Movimentacoes.Add(new Movimentacao
        {
            Id = Guid.NewGuid(),
            ContaId = contaId,
            Tipo = TipoMovimentacao.Saque,
            Valor = valor,
            SaldoApos = novoSaldo,
            CriadaEm = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        return (ResultadoSaque.Ok, novoSaldo);
    }

    public async Task<IReadOnlyList<Movimentacao>> ExtratoAsync(Guid contaId, int pagina, int tamanho) =>
        await _db.Movimentacoes
            .AsNoTracking()
            .Where(m => m.ContaId == contaId)
            .OrderByDescending(m => m.CriadaEm)   // mais recente primeiro
            .Skip((pagina - 1) * tamanho)         // paginação: pula as páginas anteriores
            .Take(tamanho)                        // e pega só uma página
            .ToListAsync();

    public async Task<bool?> AtualizarEmailAsync(Guid contaId, string novoEmail, uint versaoEsperada)
    {
        // Aqui SEM AsNoTracking: queremos que o EF vigie a entidade e gere o UPDATE.
        var conta = await _db.Contas.FirstOrDefaultAsync(c => c.Id == contaId);
        if (conta is null) return null;

        // Dizemos ao EF qual versão o cliente viu. O UPDATE sai com "WHERE xmin = versaoEsperada".
        _db.Entry(conta).Property(c => c.Versao).OriginalValue = versaoEsperada;
        conta.Email = novoEmail;

        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // 0 linhas atualizadas: alguém mudou a conta depois que o cliente leu.
            return false;
        }
    }
}
