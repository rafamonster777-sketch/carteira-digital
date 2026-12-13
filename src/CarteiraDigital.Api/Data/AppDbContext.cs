using CarteiraDigital.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CarteiraDigital.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Conta> Contas => Set<Conta>();
    public DbSet<Movimentacao> Movimentacoes => Set<Movimentacao>();
    public DbSet<Transferencia> Transferencias => Set<Transferencia>();
    public DbSet<EventoAuditoria> EventosAuditoria => Set<EventoAuditoria>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Conta>(conta =>
        {
            conta.ToTable("contas", t => t.HasCheckConstraint("ck_contas_saldo_nao_negativo", "\"Saldo\" >= 0"));
            conta.HasKey(c => c.Id);

            conta.Property(c => c.Titular).HasMaxLength(100).IsRequired();
            conta.Property(c => c.Cpf).HasMaxLength(11).IsFixedLength().IsRequired();
            conta.Property(c => c.Email).HasMaxLength(150).IsRequired();
            conta.Property(c => c.SenhaHash).HasMaxLength(200).IsRequired();
            conta.Property(c => c.Saldo).HasPrecision(18, 2);

            conta.HasIndex(c => c.Cpf).IsUnique();
            conta.HasIndex(c => c.Email).IsUnique();
        });

        modelBuilder.Entity<Movimentacao>(mov =>
        {
            mov.ToTable("movimentacoes", t => t.HasCheckConstraint("ck_mov_valor_positivo", "\"Valor\" > 0"));
            mov.HasKey(m => m.Id);

            mov.Property(m => m.Valor).HasPrecision(18, 2);
            mov.Property(m => m.SaldoApos).HasPrecision(18, 2);
            mov.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(30);
            mov.Ignore(m => m.EhSaida);

            mov.HasOne(m => m.Conta)
               .WithMany(c => c.Movimentacoes)
               .HasForeignKey(m => m.ContaId)
               .OnDelete(DeleteBehavior.Restrict);

            mov.HasOne<Transferencia>()
               .WithMany()
               .HasForeignKey(m => m.TransferenciaId)
               .OnDelete(DeleteBehavior.Restrict);

            mov.HasIndex(m => new { m.ContaId, m.CriadaEm });
        });

        modelBuilder.Entity<Transferencia>(tr =>
        {
            tr.ToTable("transferencias", t =>
            {
                t.HasCheckConstraint("ck_transf_valor_positivo", "\"Valor\" > 0");
                t.HasCheckConstraint("ck_transf_contas_diferentes", "\"ContaOrigemId\" <> \"ContaDestinoId\"");
            });
            tr.HasKey(t => t.Id);

            tr.Property(t => t.Valor).HasPrecision(18, 2);
            tr.Property(t => t.ChaveIdempotencia).HasMaxLength(64).IsRequired();
            tr.Property(t => t.HashRequisicao).HasMaxLength(64).IsFixedLength().IsRequired();

            tr.HasOne<Conta>().WithMany().HasForeignKey(t => t.ContaOrigemId).OnDelete(DeleteBehavior.Restrict);
            tr.HasOne<Conta>().WithMany().HasForeignKey(t => t.ContaDestinoId).OnDelete(DeleteBehavior.Restrict);

            // Garante no banco que a mesma chave não gera duas transferências.
            tr.HasIndex(t => new { t.ContaOrigemId, t.ChaveIdempotencia }).IsUnique();
            tr.HasIndex(t => t.ContaDestinoId);
        });

        modelBuilder.Entity<EventoAuditoria>(ev =>
        {
            ev.ToTable("eventos_auditoria");
            ev.HasKey(e => e.Id);
            ev.Property(e => e.Id).UseIdentityAlwaysColumn();
            ev.Property(e => e.Tipo).HasConversion<string>().HasMaxLength(40);
            ev.Property(e => e.Detalhes).HasMaxLength(500);
            ev.Property(e => e.Ip).HasMaxLength(45);
            ev.HasIndex(e => new { e.ContaId, e.CriadoEm });
        });
    }
}
