using CarteiraDigital.Api.Models;

namespace CarteiraDigital.Api.Repositories;

// Resultado de um saque: ou deu certo (com o saldo novo) ou diz por que falhou.
public enum ResultadoSaque { Ok, ContaNaoEncontrada, SaldoInsuficiente }

// Contrato do repositório. Agora tudo é async (Task), porque ir ao banco é I/O.
public interface IContaRepository
{
    Task<IReadOnlyList<Conta>> ListarAsync();
    Task<Conta?> BuscarPorIdAsync(Guid id);

    // Devolve null se já existir conta com o mesmo CPF.
    Task<Conta?> AdicionarAsync(Conta conta);

    // Devolve o saldo novo, ou null se a conta não existir.
    Task<decimal?> DepositarAsync(Guid contaId, decimal valor);

    Task<(ResultadoSaque Resultado, decimal? NovoSaldo)> SacarAsync(Guid contaId, decimal valor);

    Task<IReadOnlyList<Movimentacao>> ExtratoAsync(Guid contaId, int pagina, int tamanho);

    // Devolve false se outra pessoa alterou a conta antes (concorrência otimista).
    Task<bool?> AtualizarEmailAsync(Guid contaId, string novoEmail, uint versaoEsperada);
}
