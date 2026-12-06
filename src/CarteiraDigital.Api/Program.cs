using CarteiraDigital.Api.Repositories;
using Scalar.AspNetCore;

// Program.cs: configura e liga a API.
var builder = WebApplication.CreateBuilder(args);

// ---- 1. Serviços ----
builder.Services.AddControllers();
builder.Services.AddOpenApi(); // gera a descrição da API (OpenAPI)

// Singleton = uma instância só pra API inteira.
// Precisa ser assim porque os dados estão na memória desse objeto.
builder.Services.AddSingleton<IContaRepository, InMemoryContaRepository>();

var app = builder.Build();

// ---- 2. Pipeline: por onde cada requisição passa ----
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();            // /openapi/v1.json
    app.MapScalarApiReference(); // /scalar -> tela pra testar no navegador
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

// Deixa a classe Program visível para os testes de integração (etapa 6).
public partial class Program { }
