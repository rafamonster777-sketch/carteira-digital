using CarteiraDigital.Api.Servicos;
using Microsoft.AspNetCore.Mvc;

namespace CarteiraDigital.Api.Controllers;

public static class ProblemasHttp
{
    public static ObjectResult Problema(this ControllerBase controller, Falha falha)
    {
        var (status, titulo) = falha switch
        {
            Falha.NaoEncontrada => (404, "Não encontrado."),
            Falha.SaldoInsuficiente => (422, "Saldo insuficiente."),
            Falha.LimiteExcedido => (422, "Limite de saída em 24 horas excedido."),
            Falha.DestinoInvalido => (422, "Chave Pix de destino inválida."),
            Falha.ChaveIdempotenciaReutilizada => (422, "Esta Idempotency-Key já foi usada com outros dados."),
            Falha.CredenciaisInvalidas => (403, "Senha atual incorreta."),
            Falha.Conflito => (409, "A conta foi alterada por outra requisição ou o e-mail já está em uso. Busque de novo e tente outra vez."),
            _ => (400, "Requisição inválida.")
        };

        return controller.Problem(title: titulo, statusCode: status);
    }
}
