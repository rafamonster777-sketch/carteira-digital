using CarteiraDigital.Api.Models;

namespace CarteiraDigital.Api.Repositories;

// Contrato do repositório. Na etapa 2 criamos uma versão com PostgreSQL
// e o controller continua igual.
public interface IContaRepository
{
    IReadOnlyList<Conta> Listar();
    Conta? BuscarPorId(Guid id);
    bool ExisteCpf(string cpf);

    // Devolve null se já existir conta com o mesmo CPF.
    Conta? Adicionar(Conta conta);

    // Devolve o saldo novo, ou null se a conta não existir.
    decimal? Depositar(Guid contaId, decimal valor);
}
