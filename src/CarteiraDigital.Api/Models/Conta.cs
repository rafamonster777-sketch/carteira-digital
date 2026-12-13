using System.ComponentModel.DataAnnotations;

namespace CarteiraDigital.Api.Models;

public class Conta
{
    public Guid Id { get; set; }

    public string Titular { get; set; } = string.Empty;
    public string Cpf { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Hash PBKDF2 gerado pelo PasswordHasher. A senha em texto nunca é guardada.
    public string SenhaHash { get; set; } = string.Empty;

    public decimal Saldo { get; set; }

    public DateTime CriadaEm { get; set; }

    // Proteção contra força bruta no login.
    public int TentativasLoginFalhas { get; set; }
    public DateTime? BloqueadaAte { get; set; }

    // Mapeado para a coluna xmin do PostgreSQL (concorrência otimista).
    [Timestamp]
    public uint Versao { get; set; }

    public List<Movimentacao> Movimentacoes { get; set; } = new();
}
