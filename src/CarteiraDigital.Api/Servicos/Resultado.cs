namespace CarteiraDigital.Api.Servicos;

public enum Falha
{
    NaoEncontrada,
    SaldoInsuficiente,
    LimiteExcedido,
    Conflito,
    CredenciaisInvalidas,
    DestinoInvalido,
    ChaveIdempotenciaReutilizada
}

public readonly record struct Resultado<T>(T? Valor, Falha? Falha)
{
    public bool Sucesso => Falha is null;

    public static Resultado<T> Ok(T valor) => new(valor, null);
    public static Resultado<T> Erro(Falha falha) => new(default, falha);

    public static implicit operator Resultado<T>(Falha falha) => Erro(falha);
}
