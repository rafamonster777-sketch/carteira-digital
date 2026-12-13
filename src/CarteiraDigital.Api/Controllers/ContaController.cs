using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Seguranca;
using CarteiraDigital.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarteiraDigital.Api.Controllers;

// Não existe mais {id} na rota: a conta é sempre a do token.
// Assim é impossível ler ou mexer na conta de outra pessoa (BOLA/IDOR, OWASP API #1).
[ApiController]
[Route("api/conta")]
[Authorize]
public class ContaController : ControllerBase
{
    private readonly ContaService _contas;

    public ContaController(ContaService contas) => _contas = contas;

    // GET /api/conta
    [HttpGet]
    public async Task<ActionResult<ContaResponse>> Dados()
    {
        var conta = await _contas.BuscarAsync(User.ContaId());
        return conta is null ? NotFound() : Ok(ContaResponse.De(conta));
    }

    // GET /api/conta/saldo
    [HttpGet("saldo")]
    public async Task<ActionResult<SaldoResponse>> Saldo()
    {
        var conta = await _contas.BuscarAsync(User.ContaId());
        return conta is null ? NotFound() : Ok(new SaldoResponse(conta.Saldo));
    }

    // POST /api/conta/depositos
    [HttpPost("depositos")]
    public async Task<ActionResult<SaldoResponse>> Depositar(DepositoRequest request)
    {
        var resultado = await _contas.DepositarAsync(User.ContaId(), request.Valor);
        return resultado.Sucesso ? Ok(new SaldoResponse(resultado.Valor)) : this.Problema(resultado.Falha!.Value);
    }

    // POST /api/conta/saques
    [HttpPost("saques")]
    public async Task<ActionResult<SaldoResponse>> Sacar(SaqueRequest request)
    {
        var resultado = await _contas.SacarAsync(User.ContaId(), request.Valor);
        return resultado.Sucesso ? Ok(new SaldoResponse(resultado.Valor)) : this.Problema(resultado.Falha!.Value);
    }

    // GET /api/conta/extrato?pagina=1&tamanho=20
    [HttpGet("extrato")]
    public async Task<ActionResult<IEnumerable<MovimentacaoResponse>>> Extrato(
        [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20)
    {
        // Limites de paginação: ninguém pede um milhão de linhas de uma vez.
        pagina = Math.Clamp(pagina, 1, 100_000);
        tamanho = Math.Clamp(tamanho, 1, 100);

        var itens = await _contas.ExtratoAsync(User.ContaId(), pagina, tamanho);
        return Ok(itens.Select(MovimentacaoResponse.De));
    }

    // PUT /api/conta/email
    [HttpPut("email")]
    public async Task<IActionResult> AtualizarEmail(AtualizarEmailRequest request)
    {
        var resultado = await _contas.AtualizarEmailAsync(
            User.ContaId(), request.Email.Trim().ToLowerInvariant(), request.SenhaAtual, request.Versao);

        return resultado.Sucesso ? NoContent() : this.Problema(resultado.Falha!.Value);
    }
}
