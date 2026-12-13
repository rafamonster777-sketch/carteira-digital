using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---- 1. Serviços ----
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Liga o EF Core ao PostgreSQL. A connection string vem do appsettings / user-secrets.
builder.Services.AddDbContext<AppDbContext>(opcoes =>
    opcoes.UseNpgsql(builder.Configuration.GetConnectionString("Carteira")));

// Scoped = um repositório por requisição (o DbContext também é Scoped).
// Na etapa 1 era Singleton porque os dados moravam na memória do objeto. Agora moram no banco.
builder.Services.AddScoped<IContaRepository, EfContaRepository>();

var app = builder.Build();

// ---- 2. Pipeline ----
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

public partial class Program { }
