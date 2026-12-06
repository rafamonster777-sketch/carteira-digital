# Carteira Digital

Backend de uma **carteira digital (mini fintech)** em **C# / ASP.NET Core (.NET 10)**: contas, depósitos, transferências estilo Pix, extrato, login seguro, antifraude e auditoria.

Projeto de estudo construído em etapas, com foco em **backend e segurança de aplicações (AppSec)**.

## Como rodar

Pré-requisito: [.NET SDK 10](https://dotnet.microsoft.com/download).

```bash
git clone <url-do-repositorio>
cd carteira-digital
dotnet run --project src/CarteiraDigital.Api --launch-profile http
```

A API sobe em `http://localhost:5080`. Abra **http://localhost:5080/scalar** para ver e testar os endpoints.

## Endpoints (etapa 1)

| Método | Rota | O que faz |
|---|---|---|
| POST | `/api/contas` | Abre uma conta (titular, CPF, e-mail) |
| GET | `/api/contas` | Lista contas (só pra estudo, sai na etapa 4) |
| GET | `/api/contas/{id}` | Dados da conta (CPF mascarado) |
| GET | `/api/contas/{id}/saldo` | Saldo atual |
| POST | `/api/contas/{id}/depositos` | Deposita um valor |

## Estrutura

```
src/CarteiraDigital.Api/
├── Controllers/     # entrada HTTP
├── Dtos/            # formatos de entrada e saída
├── Models/          # entidades (Conta)
├── Repositories/    # onde os dados ficam (hoje em memória)
├── Validation/      # validação de CPF
└── Program.cs       # configuração e inicialização
```

## Roadmap

- [x] **Etapa 1** — Contas e depósitos em memória, validação de CPF, proteção contra condição de corrida
- [ ] **Etapa 2** — PostgreSQL + Entity Framework Core (contas e transações)
- [ ] **Etapa 3** — Transferências estilo Pix: atomicidade, concorrência, idempotência e extrato
- [ ] **Etapa 4** — Segurança: cadastro/login com JWT, hash de senha, cada usuário só acessa a própria conta
- [ ] **Etapa 5** — Antifraude e auditoria: limites, rate limiting, bloqueio de força bruta, trilha de auditoria
- [ ] **Etapa 6** — Testes com xUnit (unidade e integração)
- [ ] **Etapa 7** — Docker, GitHub Actions com scanner de segurança e deploy no Azure

Explicação de cada etapa em [`docs/`](docs/).
