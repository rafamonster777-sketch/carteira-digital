using System.ComponentModel.DataAnnotations;

namespace CarteiraDigital.Api.Validation;

// Recusa valores com mais de 2 casas decimais (ex.: 10.005).
// Sem isso o banco arredonda para NUMERIC(18,2) e o centavo "some" ou "aparece".
public class CentavosAttribute : ValidationAttribute
{
    public CentavosAttribute() : base("O valor deve ter no máximo 2 casas decimais.") { }

    public override bool IsValid(object? value) =>
        value is not decimal d || decimal.Round(d, 2) == d;
}
