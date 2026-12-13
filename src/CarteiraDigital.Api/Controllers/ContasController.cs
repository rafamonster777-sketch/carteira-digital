using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Repositories;
using CarteiraDigital.Api.Validation;
using Microsoft.AspNetCore.Mvc;

namespace CarteiraDigital.Api.Controllers;

[ApiController]
[Route("api/contas")]
public class ContasController : ControllerBase
{
    private readonly IContaRepository _repositorio;

    public ContasController(IContaRepository repositorio)
    {
        _repositorio = repositorio;
    }

    // POST /api/contas
    [HttpPost]
    public async Task<ActionResult<ContaResponse>> Abrir(CriarContaRequest request)
    {
        var conta = await _repositorio.AdicionarAsync(new Conta
        {
            Titular = request.Titular.Trim(),
            Cpf = Cpf.Limpar(request.Cpf),
            Email = request.Email.Trim().ToLowerInvariant()
        });

        if (conta is null)
            return Conflict(new ProblemDetails { Title = "Já existe uma conta com este CPF.", Status = 409 });

        return CreatedAtAction(nameof(BuscarPorId), new { id = conta.Id }, ContaResponse.De(conta));
    }

    // GET /api/contas  (só para estudo, some na etapa 4)
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ContaResponse>>> Listar() =>
        Ok((await _repositorio.ListarAsync()).Select(ContaResponse.De));

    // GET /api/contas/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ContaResponse>> BuscarPorId(Guid id)
    {
        var conta = await _repositorio.BuscarPorIdAsync(id);
        return conta is null ? NotFound() : Ok(ContaResponse.De(conta));
    }

    // GET /api/contas/{id}/saldo
    [HttpGet("{id:guid}/saldo")]
    public async Task<ActionResult<SaldoResponse>> Saldo(Guid id)
    {
        var conta = await _repositorio.BuscarPorIdAsync(id);
        return conta is null ? NotFound() : Ok(new SaldoResponse(conta.Id, conta.Saldo));
    }

    // POST /api/contas/{id}/depositos
    [HttpPost("{id:guid}/depositos")]
    public async Task<ActionResult<SaldoResponse>> Depositar(Guid id, DepositoRequest request)
    {
        var novoSaldo = await _repositorio.DepositarAsync(id, request.Valor);
        return novoSaldo is null ? NotFound() : Ok(new SaldoResponse(id, novoSaldo.Value));
    }

    // POST /api/contas/{id}/saques
    [HttpPost("{id:guid}/saques")]
    public async Task<ActionResult<SaldoResponse>> Sacar(Guid id, SaqueRequest request)
    {
        var (resultado, novoSaldo) = await _repositorio.SacarAsync(id, request.Valor);

        return resultado switch
        {
            ResultadoSaque.Ok => Ok(new SaldoResponse(id, novoSaldo!.Value)),
            ResultadoSaque.ContaNaoEncontrada => NotFound(),
            // 422: o pedido está bem escrito, mas a regra de negócio não deixa.
            _ => UnprocessableEntity(new ProblemDetails { Title = "Saldo insuficiente.", Status = 422 })
        };
    }

    // GET /api/contas/{id}/extrato?pagina=1&tamanho=20
    [HttpGet("{id:guid}/extrato")]
    public async Task<ActionResult<IEnumerable<MovimentacaoResponse>>> Extrato(
        Guid id, [FromQuery] int pagina = 1, [FromQuery] int tamanho = 20)
    {
        // Limite de página: sem isso alguém pede tamanho=1000000 e derruba o banco.
        pagina = Math.Max(pagina, 1);
        tamanho = Math.Clamp(tamanho, 1, 100);

        if (await _repositorio.BuscarPorIdAsync(id) is null) return NotFound();

        var itens = await _repositorio.ExtratoAsync(id, pagina, tamanho);
        return Ok(itens.Select(MovimentacaoResponse.De));
    }

    // PUT /api/contas/{id}/email
    [HttpPut("{id:guid}/email")]
    public async Task<IActionResult> AtualizarEmail(Guid id, AtualizarEmailRequest request)
    {
        var ok = await _repositorio.AtualizarEmailAsync(id, request.Email.Trim().ToLowerInvariant(), request.Versao);

        return ok switch
        {
            null => NotFound(),
            true => NoContent(),
            false => Conflict(new ProblemDetails
            {
                Title = "A conta foi alterada por outra requisição. Busque de novo e tente outra vez.",
                Status = 409
            })
        };
    }
}
