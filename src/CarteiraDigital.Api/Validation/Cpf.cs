using System.ComponentModel.DataAnnotations;

namespace CarteiraDigital.Api.Validation;

public static class Cpf
{
    // Remove tudo que não é dígito: "123.456.789-09" -> "12345678909".
    public static string Limpar(string cpf) => new(cpf.Where(char.IsDigit).ToArray());

    // Valida os dois dígitos verificadores do CPF (o algoritmo oficial da Receita).
    public static bool EhValido(string? cpf)
    {
        if (string.IsNullOrWhiteSpace(cpf)) return false;

        var numeros = Limpar(cpf);
        if (numeros.Length != 11) return false;

        // "111.111.111-11" passa na conta, mas não é CPF válido.
        if (numeros.Distinct().Count() == 1) return false;

        var digitos = numeros.Select(c => c - '0').ToArray();

        return digitos[9] == CalcularDigito(digitos, 9) && digitos[10] == CalcularDigito(digitos, 10);
    }

    // Multiplica cada dígito por um peso decrescente, soma e tira o resto da divisão por 11.
    private static int CalcularDigito(int[] digitos, int quantidade)
    {
        var soma = 0;
        for (var i = 0; i < quantidade; i++)
            soma += digitos[i] * (quantidade + 1 - i);

        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    // Mostra só o miolo do CPF: "***.456.789-**".
    // Nunca devolva dado pessoal completo sem necessidade (LGPD).
    public static string Mascarar(string cpf) =>
        cpf.Length == 11 ? $"***.{cpf[3..6]}.{cpf[6..9]}-**" : "***";
}

// Atributo de validação próprio: permite escrever [CpfValido] em cima de um campo,
// igual a [Required]. O ASP.NET roda isso sozinho antes de chegar no controller.
public class CpfValidoAttribute : ValidationAttribute
{
    public CpfValidoAttribute() : base("CPF inválido.") { }

    public override bool IsValid(object? value) => value is null || Cpf.EhValido(value as string);
}
