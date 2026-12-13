using System.ComponentModel.DataAnnotations;

namespace CarteiraDigital.Api.Models;

// Entidade principal: vira a tabela "contas" no PostgreSQL.
public class Conta
{
    // Chave primária. Guid continua aqui pelo mesmo motivo da etapa 1:
    // ids sequenciais (1, 2, 3) deixam um atacante "chutar" a conta dos outros (BOLA/IDOR).
    public Guid Id { get; set; }

    public string Titular { get; set; } = string.Empty;
    public string Cpf { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Dinheiro: sempre decimal no C#, NUMERIC(18,2) no banco.
    public decimal Saldo { get; set; }

    public DateTime CriadaEm { get; set; }

    // Concorrência otimista. No PostgreSQL toda linha tem uma coluna escondida
    // chamada xmin, que muda sozinha a cada UPDATE. O Npgsql mapeia [Timestamp] + uint para ela.
    // Se duas pessoas editarem a mesma conta ao mesmo tempo, a segunda recebe erro em vez
    // de apagar a mudança da primeira sem perceber.
    [Timestamp]
    public uint Versao { get; set; }

    // Navegação: a lista de movimentações desta conta (o extrato).
    public List<Movimentacao> Movimentacoes { get; set; } = new();
}
