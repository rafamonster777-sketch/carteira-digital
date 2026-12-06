namespace CarteiraDigital.Api.Models;

// Entidade principal da carteira: a conta de um cliente.
public class Conta
{
    // Guid = identificador aleatório. Ids sequenciais (1, 2, 3) deixariam um atacante
    // "chutar" a conta dos outros. Isso é uma falha clássica (BOLA / IDOR, OWASP API #1).
    public Guid Id { get; set; }

    public string Titular { get; set; } = string.Empty;

    // Guardamos o CPF só com números ("12345678909"), sem pontos e traço.
    public string Cpf { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    // DINHEIRO É SEMPRE decimal, NUNCA double/float.
    // double tem erro de arredondamento: 0.1 + 0.2 = 0.30000000000000004.
    // Em banco, um centavo errado vira processo.
    public decimal Saldo { get; set; }

    public DateTime CriadaEm { get; set; }
}
