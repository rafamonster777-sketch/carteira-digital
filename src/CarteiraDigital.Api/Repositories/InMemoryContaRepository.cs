using System.Collections.Concurrent;
using CarteiraDigital.Api.Models;

namespace CarteiraDigital.Api.Repositories;

// Guarda as contas na memória. Reiniciou a API, perdeu tudo. Serve pra etapa 1.
public class InMemoryContaRepository : IContaRepository
{
    // Dicionário seguro para várias threads (vários usuários ao mesmo tempo).
    private readonly ConcurrentDictionary<Guid, Conta> _contas = new();

    // "Trava" usada nas operações que mexem em saldo ou checam CPF.
    private readonly object _trava = new();

    public IReadOnlyList<Conta> Listar() => _contas.Values.OrderBy(c => c.CriadaEm).ToList();

    public Conta? BuscarPorId(Guid id) => _contas.TryGetValue(id, out var conta) ? conta : null;

    public bool ExisteCpf(string cpf) => _contas.Values.Any(c => c.Cpf == cpf);

    public Conta? Adicionar(Conta conta)
    {
        // lock: só uma thread por vez entra aqui. Sem isso, duas requisições
        // simultâneas com o mesmo CPF poderiam passar no "ExisteCpf" e criar duas contas.
        // Esse bug se chama race condition (condição de corrida).
        lock (_trava)
        {
            if (ExisteCpf(conta.Cpf)) return null;

            conta.Id = Guid.NewGuid();
            conta.Saldo = 0m;              // toda conta nasce zerada, quem decide é o servidor
            conta.CriadaEm = DateTime.UtcNow;
            _contas[conta.Id] = conta;
            return conta;
        }
    }

    public decimal? Depositar(Guid contaId, decimal valor)
    {
        // "Saldo += valor" parece uma operação só, mas são três: ler, somar, gravar.
        // Dois depósitos ao mesmo tempo poderiam ler o mesmo saldo e um deles se perder.
        lock (_trava)
        {
            if (!_contas.TryGetValue(contaId, out var conta)) return null;

            conta.Saldo += valor;
            return conta.Saldo;
        }
    }
}
