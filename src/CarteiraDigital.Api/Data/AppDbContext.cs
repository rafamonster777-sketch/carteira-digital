using CarteiraDigital.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CarteiraDigital.Api.Data;

// DbContext = a "sessão de trabalho" com o banco.
// O ASP.NET cria um por requisição (Scoped) e descarta no fim.
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Cada DbSet é uma tabela vista pelo C#.
    public DbSet<Conta> Contas => Set<Conta>();
    public DbSet<Movimentacao> Movimentacoes => Set<Movimentacao>();

    // Aqui descrevemos as regras das tabelas. O EF Core transforma isso em SQL na migration.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Conta>(conta =>
        {
            conta.ToTable("contas");
            conta.HasKey(c => c.Id);

            conta.Property(c => c.Titular).HasMaxLength(100).IsRequired();
            conta.Property(c => c.Cpf).HasMaxLength(11).IsFixedLength().IsRequired();
            conta.Property(c => c.Email).HasMaxLength(150).IsRequired();
            conta.Property(c => c.Saldo).HasPrecision(18, 2);

            // UNIQUE: o banco recusa CPF repetido. Substitui o lock da etapa 1.
            conta.HasIndex(c => c.Cpf).IsUnique();

            // CHECK: mesmo com bug no C#, o banco nunca aceita saldo negativo.
            conta.ToTable(t => t.HasCheckConstraint("ck_contas_saldo_nao_negativo", "\"Saldo\" >= 0"));
        });

        modelBuilder.Entity<Movimentacao>(mov =>
        {
            mov.ToTable("movimentacoes", t => t.HasCheckConstraint("ck_mov_valor_positivo", "\"Valor\" > 0"));
            mov.HasKey(m => m.Id);

            mov.Property(m => m.Valor).HasPrecision(18, 2);
            mov.Property(m => m.SaldoApos).HasPrecision(18, 2);

            // Guarda o enum como texto ("Deposito") em vez de número (0).
            // Quem olhar o banco entende sem abrir o código.
            mov.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);

            // Relacionamento 1 conta : N movimentações, pela FK ContaId.
            // Restrict: não deixa apagar uma conta que tem extrato (dinheiro não some).
            mov.HasOne(m => m.Conta)
               .WithMany(c => c.Movimentacoes)
               .HasForeignKey(m => m.ContaId)
               .OnDelete(DeleteBehavior.Restrict);

            // Índice para o extrato: busca por conta, ordenado por data.
            mov.HasIndex(m => new { m.ContaId, m.CriadaEm });
        });
    }
}
