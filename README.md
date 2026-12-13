# Carteira Digital

Backend de uma carteira digital (mini fintech) que estou construindo em C# / ASP.NET Core (.NET 10): contas, depósitos, saques, extrato e, nas próximas etapas, transferências estilo Pix, login seguro, antifraude e auditoria.

Estou fazendo o projeto em etapas para estudar backend e segurança de aplicações (AppSec). Cada etapa resolve um problema real de sistema financeiro.

## O que já funciona (etapa 2)

- Contas guardadas no **PostgreSQL** com **Entity Framework Core** e migrations.
- Depósito e saque com **UPDATE atômico** dentro de transação. Na etapa 1 eu usava `lock` em memória; agora quem garante a consistência é o banco. Dez saques simultâneos numa conta com saldo para um só resultam em um saque aprovado e nove recusados.
- Regras protegidas no próprio banco: CPF único (`UNIQUE`), saldo nunca negativo e valor de movimentação sempre positivo (`CHECK`).
- **Extrato** paginado: cada depósito ou saque vira uma linha com o saldo logo depois dele, o que também serve de trilha de auditoria.
- **Concorrência otimista** na troca de e-mail, usando a coluna `xmin` do PostgreSQL: se duas pessoas editarem a mesma conta ao mesmo tempo, a segunda recebe 409 em vez de sobrescrever a primeira.
- Ids em `Guid` (evita adivinhar a conta dos outros, BOLA/IDOR), CPF mascarado na resposta e DTO de entrada sem campo de saldo (evita mass assignment).

## Como rodar

Pré-requisitos: .NET SDK 10 e Docker.

```bash
git clone https://github.com/rafamonster777-sketch/carteira-digital.git
cd carteira-digital

# 1. Sobe o PostgreSQL
docker compose up -d

# 2. Cria as tabelas (instale a ferramenta uma vez: dotnet tool install --global dotnet-ef)
dotnet ef database update --project src/CarteiraDigital.Api

# 3. Sobe a API
dotnet run --project src/CarteiraDigital.Api --launch-profile http
```

A API sobe em `http://localhost:5080`. Abra `http://localhost:5080/scalar` para ver e testar os endpoints.

A senha do banco em `appsettings.Development.json` é só para desenvolvimento local.

## Endpoints

| Método | Rota | O que faz |
|---|---|---|
| POST | `/api/contas` | Abre uma conta (titular, CPF, e-mail) |
| GET | `/api/contas` | Lista contas (só para estudo, sai na etapa 4) |
| GET | `/api/contas/{id}` | Dados da conta (CPF mascarado) |
| GET | `/api/contas/{id}/saldo` | Saldo atual |
| POST | `/api/contas/{id}/depositos` | Deposita um valor |
| POST | `/api/contas/{id}/saques` | Saca um valor (422 se não houver saldo) |
| GET | `/api/contas/{id}/extrato?pagina=1&tamanho=20` | Extrato paginado (máximo 100 por página) |
| PUT | `/api/contas/{id}/email` | Troca o e-mail com controle de versão (409 se houve conflito) |

## Estrutura

```
src/CarteiraDigital.Api/
├── Controllers/    # entrada HTTP
├── Data/           # AppDbContext: tabelas, índices e regras do banco
├── Dtos/           # formatos de entrada e saída
├── Migrations/     # histórico do esquema do banco
├── Models/         # entidades (Conta, Movimentacao)
├── Repositories/   # acesso ao banco com EF Core
├── Validation/     # validação de CPF
└── Program.cs      # configuração e inicialização
```

## Roadmap

- [x] **Etapa 1**: contas e depósitos em memória, validação de CPF, proteção contra condição de corrida
- [x] **Etapa 2**: PostgreSQL + Entity Framework Core, saques, extrato e concorrência no banco
- [ ] **Etapa 3**: transferências estilo Pix com atomicidade, idempotência e extrato
- [ ] **Etapa 4**: segurança com cadastro/login JWT, hash de senha e cada usuário acessando só a própria conta
- [ ] **Etapa 5**: antifraude e auditoria com limites, rate limiting e bloqueio de força bruta
- [ ] **Etapa 6**: testes com xUnit (unidade e integração)
- [ ] **Etapa 7**: Docker, GitHub Actions com scanner de segurança e deploy no Azure
