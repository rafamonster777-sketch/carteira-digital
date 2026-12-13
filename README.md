# Carteira Digital

[![CI](https://github.com/rafamonster777-sketch/carteira-digital/actions/workflows/ci.yml/badge.svg)](https://github.com/rafamonster777-sketch/carteira-digital/actions/workflows/ci.yml)
[![CodeQL](https://github.com/rafamonster777-sketch/carteira-digital/actions/workflows/codeql.yml/badge.svg)](https://github.com/rafamonster777-sketch/carteira-digital/actions/workflows/codeql.yml)

Backend de uma carteira digital (mini fintech) em C# / ASP.NET Core (.NET 10) com PostgreSQL: cadastro e login com JWT, depósito, saque, extrato e transferências estilo Pix, com antifraude, auditoria e foco em segurança de aplicações (AppSec).

## Funcionalidades

- **Cadastro e login** com senha em hash PBKDF2 e token JWT (30 min).
- **Acesso só à própria conta**: as rotas não recebem id de conta, ele vem do token (sem BOLA/IDOR).
- **Transferências por chave Pix** (CPF ou e-mail) com **idempotência**: o cliente manda um `Idempotency-Key` e repetir a requisição nunca transfere duas vezes.
- **Consistência no banco**: UPDATE atômico, transação, `SELECT ... FOR UPDATE` em ordem fixa (sem deadlock), `CHECK` de saldo nunca negativo e `UNIQUE` em CPF, e-mail e chave de idempotência.
- **Antifraude**: limite por operação, limite de saída em 24 horas, rate limiting e bloqueio após 5 senhas erradas.
- **Auditoria**: eventos de login, bloqueio, saque, transferência e recusas numa tabela que o próprio banco impede de alterar ou apagar.
- **Testes**: 52 testes xUnit (unidade e integração contra PostgreSQL real), incluindo saques e transferências concorrentes.
- **CI**: GitHub Actions com build, testes, checagem de pacotes vulneráveis, build da imagem Docker e CodeQL.

## Como rodar

### Com Docker

Crie um arquivo `.env` na raiz (ele não vai para o Git):

```
JWT_CHAVE=troque-por-um-texto-aleatorio-com-32-ou-mais-caracteres
POSTGRES_SENHA=troque-esta-senha
```

```bash
docker compose up --build
```

A API sobe em `http://localhost:8080`.

### Local (.NET 10 + PostgreSQL)

Com um PostgreSQL em `localhost:5432` (usuário e senha `postgres`, só para desenvolvimento):

```bash
dotnet run --project src/CarteiraDigital.Api --launch-profile http
```

As migrations são aplicadas sozinhas em desenvolvimento. Abra `http://localhost:5080/scalar` para testar os endpoints (faça login e cole o token em Authentication).

### Testes

```bash
dotnet test
```

Os testes usam o banco `carteira_testes` (troque com a variável `CARTEIRA_TESTES_DB`).

## Endpoints

| Método | Rota | O que faz |
|---|---|---|
| POST | `/api/auth/cadastro` | Cria a conta (titular, CPF, e-mail, senha) |
| POST | `/api/auth/login` | Devolve o token JWT |
| GET | `/api/conta` | Dados da conta logada (CPF mascarado) |
| GET | `/api/conta/saldo` | Saldo |
| POST | `/api/conta/depositos` | Depósito (até R$ 50.000 por operação) |
| POST | `/api/conta/saques` | Saque (até R$ 5.000, conta no limite de 24h) |
| GET | `/api/conta/extrato?pagina=1&tamanho=20` | Extrato paginado (máximo 100 por página) |
| PUT | `/api/conta/email` | Troca o e-mail (exige senha atual e versão) |
| POST | `/api/transferencias` | Transferência por chave Pix (header `Idempotency-Key` obrigatório) |

## Segurança

| Risco | Proteção |
|---|---|
| Acesso à conta de outra pessoa (OWASP API #1) | Conta sempre vem do token; ids em Guid |
| Senha vazada do banco | PBKDF2 com salt (`PasswordHasher`) |
| Força bruta no login | Rate limit por IP + bloqueio de 15 min após 5 erros |
| Descobrir quem tem conta | Mesma resposta e mesmo tempo para e-mail inexistente e senha errada |
| Token falsificado ou `alg: none` | Só HS256, chave de 32+ bytes validada na inicialização, emissor e audiência conferidos |
| Mass assignment (OWASP API #3) | DTOs sem campo de saldo |
| Gasto duplo em requisições simultâneas | Trava de linha + UPDATE condicional + CHECK no banco |
| Transferência duplicada por retry | Idempotency-Key com índice único |
| Apagar rastros | Trigger que bloqueia UPDATE, DELETE e TRUNCATE na auditoria |
| Abuso de recursos (OWASP API #4) | Rate limit, corpo máximo de 64 KB, paginação limitada |
| Vazamento de dados | CPF mascarado, `Cache-Control: no-store`, headers de segurança, erros sem stack trace |

## Estrutura

```
src/CarteiraDigital.Api/
├── Auditoria/       # registro de eventos
├── Configuracao/    # opções validadas (JWT, limites, rate limit)
├── Controllers/     # entrada HTTP
├── Data/            # AppDbContext e regras do banco
├── Dtos/            # entrada e saída com validação
├── Migrations/      # histórico do esquema
├── Models/          # Conta, Movimentacao, Transferencia, EventoAuditoria
├── Seguranca/       # JWT, rate limit e headers
├── Servicos/        # regras de negócio
└── Validation/      # CPF e centavos
tests/CarteiraDigital.Tests/
├── Unidade/
└── Integracao/
```
