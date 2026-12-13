using System.ComponentModel.DataAnnotations;
using CarteiraDigital.Api.Dtos;
using CarteiraDigital.Api.Seguranca;
using CarteiraDigital.Api.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarteiraDigital.Api.Controllers;

[ApiController]
[Route("api/transferencias")]
[Authorize]
public class TransferenciasController : ControllerBase
{
    private readonly TransferenciaService _transferencias;

    public TransferenciasController(TransferenciaService transferencias) => _transferencias = transferencias;

    // POST /api/transferencias
    // Header obrigatório: Idempotency-Key (gerado pelo cliente, ex.: um GUID novo por transferência).
    [HttpPost]
    public async Task<ActionResult<TransferenciaResponse>> Transferir(
        [FromHeader(Name = "Idempotency-Key")]
        [Required(ErrorMessage = "O header Idempotency-Key é obrigatório.")]
        [StringLength(64, MinimumLength = 8, ErrorMessage = "Idempotency-Key deve ter entre 8 e 64 caracteres.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "Idempotency-Key aceita só letras, números, - e _.")]
        string chaveIdempotencia,
        TransferenciaRequest request)
    {
        var resultado = await _transferencias.TransferirAsync(
            User.ContaId(), chaveIdempotencia, request.ChaveDestino, request.Valor);

        if (!resultado.Sucesso) return this.Problema(resultado.Falha!.Value);

        var (dados, repetida) = resultado.Valor!;

        // Repetição da mesma chave: devolve o resultado original com 200, sem criar outra.
        return repetida ? Ok(dados) : Created($"/api/transferencias/{dados.Id}", dados);
    }
}
