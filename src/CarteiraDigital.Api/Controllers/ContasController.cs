using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Repositories;
using CarteiraDigital.Api.Validation;
using Microsoft.AspNetCore.Mvc;

namespace CarteiraDigital.Api.Controllers;

// Controller = porta de entrada HTTP. Recebe, delega, responde com o status certo.
[ApiController]
[Route("api/contas")]
public class ContasController : ControllerBase
{
    private readonly IContaRepository _repositorio;

    // Injeção de dependência: o ASP.NET entrega o repositório pronto.
    public ContasController(IContaRepository repositorio)
    {
        _repositorio = repositorio;
    }

    // POST /api/contas  -> abre uma conta
    [HttpPost]
    public ActionResult<ContaResponse> Abrir(CriarContaRequest request)
    {
        var conta = _repositorio.Adicionar(new Conta
        {
            Titular = request.Titular.Trim(),
            Cpf = Cpf.Limpar(request.Cpf),
            Email = request.Email.Trim().ToLowerInvariant()
        });

        // 409 Conflict: o pedido é válido, mas conflita com algo que já existe.
        if (conta is null)
            return Conflict(new ProblemDetails { Title = "Já existe uma conta com este CPF.", Status = 409 });

        // 201 Created + cabeçalho Location com o endereço da conta nova.
        return CreatedAtAction(nameof(BuscarPorId), new { id = conta.Id }, ContaResponse.De(conta));
    }

    // GET /api/contas  -> lista todas
    // ATENÇÃO: isso só existe pra estudo. Numa fintech real ninguém lista as contas
    // de todos os clientes. Na etapa 4 (segurança) essa rota vai sumir.
    [HttpGet]
    public ActionResult<IEnumerable<ContaResponse>> Listar() =>
        Ok(_repositorio.Listar().Select(ContaResponse.De));

    // GET /api/contas/{id}
    [HttpGet("{id:guid}")]
    public ActionResult<ContaResponse> BuscarPorId(Guid id)
    {
        var conta = _repositorio.BuscarPorId(id);
        return conta is null ? NotFound() : Ok(ContaResponse.De(conta));
    }

    // GET /api/contas/{id}/saldo
    [HttpGet("{id:guid}/saldo")]
    public ActionResult<SaldoResponse> Saldo(Guid id)
    {
        var conta = _repositorio.BuscarPorId(id);
        return conta is null ? NotFound() : Ok(new SaldoResponse(conta.Id, conta.Saldo));
    }

    // POST /api/contas/{id}/depositos  -> deposita um valor
    // É POST (e não PUT) porque cada depósito é um evento novo, não a edição de algo.
    [HttpPost("{id:guid}/depositos")]
    public ActionResult<SaldoResponse> Depositar(Guid id, DepositoRequest request)
    {
        var novoSaldo = _repositorio.Depositar(id, request.Valor);
        return novoSaldo is null ? NotFound() : Ok(new SaldoResponse(id, novoSaldo.Value));
    }
}
