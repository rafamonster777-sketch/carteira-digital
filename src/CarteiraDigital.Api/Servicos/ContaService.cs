using CarteiraDigital.Api.Auditoria;
using CarteiraDigital.Api.Configuracao;
using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Seguranca;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CarteiraDigital.Api.Servicos;

public class ContaService
{
    // Hash de uma senha qualquer, usado quando o e-mail não existe.
    // Verificar contra ele gasta o mesmo tempo, então o tempo de resposta não revela quem tem conta.
    private static readonly string HashFalso = new PasswordHasher<Conta>().HashPassword(new Conta(), Guid.NewGuid().ToString());

    private readonly AppDbContext _db;
    private readonly IPasswordHasher<Conta> _hasher;
    private readonly TokenService _tokens;
    private readonly IAuditoria _auditoria;
    private readonly LimitesOpcoes _limites;
    private readonly TimeProvider _relogio;

    public ContaService(AppDbContext db, IPasswordHasher<Conta> hasher, TokenService tokens, IAuditoria auditoria,
        IOptions<LimitesOpcoes> limites, TimeProvider relogio)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _auditoria = auditoria;
        _limites = limites.Value;
        _relogio = relogio;
    }

    private DateTime Agora => _relogio.GetUtcNow().UtcDateTime;

    public async Task<Resultado<Conta>> CadastrarAsync(string titular, string cpf, string email, string senha)
    {
        var conta = new Conta
        {
            Id = Guid.NewGuid(),
            Titular = titular,
            Cpf = cpf,
            Email = email,
            Saldo = 0m,
            CriadaEm = Agora
        };
        conta.SenhaHash = _hasher.HashPassword(conta, senha);

        _db.Contas.Add(conta);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.ViolouUnique())
        {
            return Falha.Conflito;
        }

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.ContaCriada, conta.Id);
        return Resultado<Conta>.Ok(conta);
    }

    public async Task<Resultado<TokenGerado>> LoginAsync(string email, string senha)
    {
        var conta = await _db.Contas.AsNoTracking().FirstOrDefaultAsync(c => c.Email == email);

        if (conta is null)
        {
            _hasher.VerifyHashedPassword(new Conta(), HashFalso, senha);
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.LoginFalha, null, "e-mail inexistente");
            return Falha.CredenciaisInvalidas;
        }

        var resultado = _hasher.VerifyHashedPassword(conta, conta.SenhaHash, senha);

        // Bloqueada: recusa mesmo com a senha certa, com a mesma resposta de senha errada.
        if (conta.BloqueadaAte > Agora)
        {
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.LoginFalha, conta.Id, "conta bloqueada");
            return Falha.CredenciaisInvalidas;
        }

        if (resultado == PasswordVerificationResult.Failed)
        {
            await RegistrarSenhaErradaAsync(conta, "login: senha incorreta");
            return Falha.CredenciaisInvalidas;
        }

        var novoHash = resultado == PasswordVerificationResult.SuccessRehashNeeded
            ? _hasher.HashPassword(conta, senha)
            : conta.SenhaHash;

        await _db.Contas.Where(c => c.Id == conta.Id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.TentativasLoginFalhas, 0)
            .SetProperty(c => c.BloqueadaAte, (DateTime?)null)
            .SetProperty(c => c.SenhaHash, novoHash));

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.LoginSucesso, conta.Id);
        return Resultado<TokenGerado>.Ok(_tokens.Gerar(conta.Id));
    }

    // Conta a senha errada (no login ou na troca de e-mail) e bloqueia ao chegar no limite.
    private async Task RegistrarSenhaErradaAsync(Conta conta, string detalhe)
    {
        var maximo = _limites.TentativasLoginAntesDoBloqueio;
        var agora = Agora;
        DateTime? bloqueio = agora.AddMinutes(_limites.MinutosBloqueioLogin);

        // Incremento atômico no banco: tentativas paralelas não se perdem.
        // Se um bloqueio antigo já venceu, a contagem recomeça do 1.
        await _db.Contas.Where(c => c.Id == conta.Id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.TentativasLoginFalhas,
                c => c.BloqueadaAte != null && c.BloqueadaAte <= agora ? 1 : c.TentativasLoginFalhas + 1)
            .SetProperty(c => c.BloqueadaAte,
                c => (c.BloqueadaAte != null && c.BloqueadaAte <= agora ? 1 : c.TentativasLoginFalhas + 1) >= maximo
                    ? bloqueio
                    : (c.BloqueadaAte != null && c.BloqueadaAte <= agora ? (DateTime?)null : c.BloqueadaAte)));

        var tentativas = conta.BloqueadaAte is not null && conta.BloqueadaAte <= agora ? 1 : conta.TentativasLoginFalhas + 1;
        await _auditoria.RegistrarAsync(
            tentativas >= maximo ? TipoEventoAuditoria.ContaBloqueada : TipoEventoAuditoria.LoginFalha, conta.Id, detalhe);
    }

    public Task<Conta?> BuscarAsync(Guid contaId) =>
        _db.Contas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == contaId);

    public async Task<Resultado<decimal>> DepositarAsync(Guid contaId, decimal valor)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync();

        var linhas = await _db.Contas
            .Where(c => c.Id == contaId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo + valor));

        if (linhas == 0) return Falha.NaoEncontrada;

        var novoSaldo = await LerSaldoAsync(contaId);
        _db.Movimentacoes.Add(NovaMovimentacao(contaId, TipoMovimentacao.Deposito, valor, novoSaldo));
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.Deposito, contaId, $"valor={valor:F2}");
        return Resultado<decimal>.Ok(novoSaldo);
    }

    public async Task<Resultado<decimal>> SacarAsync(Guid contaId, decimal valor)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync();

        // Trava a conta: dois saques ao mesmo tempo não conseguem furar o limite diário.
        await _db.TravarContasAsync(contaId);
        if (!await _db.Contas.AnyAsync(c => c.Id == contaId)) return Falha.NaoEncontrada;

        var saidas = await _db.SaidasUltimas24hAsync(contaId, Agora);
        if (saidas + valor > _limites.SaidaMaximaEm24h)
        {
            await _auditoria.RegistrarAsync(TipoEventoAuditoria.LimiteExcedido, contaId, $"saque valor={valor:F2}");
            return Falha.LimiteExcedido;
        }

        // A condição de saldo vai dentro do UPDATE: o banco nunca deixa o saldo negativo.
        var linhas = await _db.Contas
            .Where(c => c.Id == contaId && c.Saldo >= valor)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Saldo, c => c.Saldo - valor));

        if (linhas == 0) return Falha.SaldoInsuficiente;

        var novoSaldo = await LerSaldoAsync(contaId);
        _db.Movimentacoes.Add(NovaMovimentacao(contaId, TipoMovimentacao.Saque, valor, novoSaldo));
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.Saque, contaId, $"valor={valor:F2}");
        return Resultado<decimal>.Ok(novoSaldo);
    }

    public async Task<IReadOnlyList<Movimentacao>> ExtratoAsync(Guid contaId, int pagina, int tamanho) =>
        await _db.Movimentacoes
            .AsNoTracking()
            .Where(m => m.ContaId == contaId)
            .OrderByDescending(m => m.CriadaEm)
            .ThenByDescending(m => m.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync();

    public async Task<Resultado<bool>> AtualizarEmailAsync(Guid contaId, string novoEmail, string senhaAtual, uint versaoEsperada)
    {
        var conta = await _db.Contas.FirstOrDefaultAsync(c => c.Id == contaId);
        if (conta is null) return Falha.NaoEncontrada;

        // Com token roubado, dá para tentar adivinhar a senha por aqui: conta no mesmo limite do login.
        if (conta.BloqueadaAte > Agora) return Falha.CredenciaisInvalidas;

        if (_hasher.VerifyHashedPassword(conta, conta.SenhaHash, senhaAtual) == PasswordVerificationResult.Failed)
        {
            await RegistrarSenhaErradaAsync(conta, "troca de e-mail: senha incorreta");
            return Falha.CredenciaisInvalidas;
        }

        var emailAntigo = conta.Email;
        _db.Entry(conta).Property(c => c.Versao).OriginalValue = versaoEsperada;
        conta.Email = novoEmail;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Falha.Conflito;
        }
        catch (DbUpdateException ex) when (ex.ViolouUnique())
        {
            return Falha.Conflito;
        }

        await _auditoria.RegistrarAsync(TipoEventoAuditoria.EmailAlterado, contaId, $"de {MascararEmail(emailAntigo)}");
        return Resultado<bool>.Ok(true);
    }

    private Task<decimal> LerSaldoAsync(Guid contaId) =>
        _db.Contas.Where(c => c.Id == contaId).Select(c => c.Saldo).SingleAsync();

    private Movimentacao NovaMovimentacao(Guid contaId, TipoMovimentacao tipo, decimal valor, decimal saldoApos) => new()
    {
        Id = Guid.NewGuid(),
        ContaId = contaId,
        Tipo = tipo,
        Valor = valor,
        SaldoApos = saldoApos,
        CriadaEm = Agora
    };

    internal static string MascararEmail(string email)
    {
        var arroba = email.IndexOf('@');
        return arroba <= 1 ? "***" + email[Math.Max(arroba, 0)..] : email[0] + "***" + email[arroba..];
    }
}
