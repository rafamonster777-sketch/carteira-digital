using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Seguranca;
using CarteiraDigital.Api.Servicos;
using CarteiraDigital.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CarteiraDigital.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(PoliticasRateLimit.Autenticacao)]
public class AuthController : ControllerBase
{
    private readonly ContaService _contas;

    public AuthController(ContaService contas) => _contas = contas;

    // POST /api/auth/cadastro
    [HttpPost("cadastro")]
    public async Task<ActionResult<ContaResponse>> Cadastrar(CadastroRequest request)
    {
        var resultado = await _contas.CadastrarAsync(
            request.Titular.Trim(),
            Cpf.Limpar(request.Cpf),
            request.Email.Trim().ToLowerInvariant(),
            request.Senha);

        if (!resultado.Sucesso)
            return Conflict(new ProblemDetails { Title = "CPF ou e-mail já cadastrado.", Status = 409 });

        return Created("/api/conta", ContaResponse.De(resultado.Valor!));
    }

    // POST /api/auth/login
    [HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request)
    {
        var resultado = await _contas.LoginAsync(request.Email.Trim().ToLowerInvariant(), request.Senha);

        // Mesma resposta para e-mail inexistente, senha errada e conta bloqueada.
        if (!resultado.Sucesso)
            return Unauthorized(new ProblemDetails
            {
                Title = "E-mail ou senha inválidos, ou acesso temporariamente bloqueado.",
                Status = 401
            });

        return Ok(new TokenResponse(resultado.Valor!.Token, resultado.Valor.ExpiraEm));
    }
}
