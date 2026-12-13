using CarteiraDigital.Api.Auditoria;
using CarteiraDigital.Api.Configuracao;
using CarteiraDigital.Api.Data;
using CarteiraDigital.Api.Models;
using CarteiraDigital.Api.Seguranca;
using CarteiraDigital.Api.Servicos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;                    // não anuncia "Kestrel" no header Server
    k.Limits.MaxRequestBodySize = 64 * 1024;      // nenhum endpoint precisa de mais de 64 KB
});

// ---- Configuração validada na inicialização (a API nem sobe com chave JWT fraca) ----
builder.Services.AddOptions<JwtOpcoes>().BindConfiguration(JwtOpcoes.Secao).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<LimitesOpcoes>().BindConfiguration(LimitesOpcoes.Secao).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<RateLimitOpcoes>().BindConfiguration(RateLimitOpcoes.Secao).ValidateDataAnnotations().ValidateOnStart();

// ---- Banco ----
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Carteira")));

// ---- Serviços ----
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IPasswordHasher<Conta>, PasswordHasher<Conta>>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IAuditoria, AuditoriaService>();
builder.Services.AddScoped<ContaService>();
builder.Services.AddScoped<TransferenciaService>();

// ---- Autenticação JWT ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOpcoes>>((o, jwt) =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Emissor,
            ValidAudience = jwt.Value.Audiencia,
            IssuerSigningKey = TokenService.ChaveDeAssinatura(jwt.Value),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],   // recusa alg "none" e troca de algoritmo
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

// Seguro por padrão: todo endpoint exige login, a não ser que diga [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddRateLimitCarteira(
    builder.Configuration.GetSection(RateLimitOpcoes.Secao).Get<RateLimitOpcoes>() ?? new RateLimitOpcoes());

builder.Services.AddControllers();
builder.Services.AddProblemDetails();   // erros no formato padrão, sem stack trace para o cliente
// Documenta o login por Bearer token para dar para testar tudo pelo Scalar.
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Components ??= new OpenApiComponents();
    doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    doc.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    };
    doc.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] }];
    return Task.CompletedTask;
}));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Banco:AplicarMigrationsNaInicializacao"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// ---- Pipeline ----
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCabecalhosSeguranca();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
