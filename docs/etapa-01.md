# Etapa 1 — Contas e depósitos

Objetivo: entender como uma API ASP.NET Core é organizada e já pensar como fintech: dinheiro, dados pessoais e concorrência.

## O caminho de uma requisição

```
Cliente (Scalar, app, site)
   │  POST /api/contas/{id}/depositos   { "valor": 150.75 }
   ▼
Program.cs (pipeline) → validação do DTO → ContasController → IContaRepository → memória
   ▲                                                                              │
   └────────────────────  200 OK  { "contaId": "...", "saldo": 150.75 }  ◄────────┘
```

## Leia os arquivos nesta ordem

1. **`Models/Conta.cs`** — a conta. Repare que `Saldo` é `decimal`.
2. **`Validation/Cpf.cs`** — validação real do CPF (dígitos verificadores) e a máscara.
3. **`Dtos/ContaDtos.cs`** — o que entra e o que sai. Repare que `CriarContaRequest` não tem `Saldo`.
4. **`Repositories/IContaRepository.cs`** e **`InMemoryContaRepository.cs`** — onde estão os `lock`.
5. **`Controllers/ContasController.cs`** — as rotas e os status HTTP.
6. **`Program.cs`** — onde tudo é ligado.

## Conceitos desta etapa

| Conceito | Onde | Por que importa |
|---|---|---|
| REST e status HTTP | Controller | 200, 201, 400, 404, 409. Cai em toda entrevista de backend. |
| `decimal` pra dinheiro | `Conta.Saldo` | `double` erra centavos (0.1 + 0.2 ≠ 0.3). |
| DTO separado do Model | `Dtos/` | O cliente não consegue mandar `saldo: 1000000`. Evita *mass assignment* (OWASP API #3). |
| Validação de entrada | `[Required]`, `[Range]`, `[CpfValido]` | Nunca confie no cliente. Depósito negativo ou de R$ 1 milhão é barrado antes do controller. |
| Dado pessoal mascarado | `Cpf.Mascarar` | LGPD: só mostre o necessário. |
| Guid como Id | `Conta.Id` | Ids sequenciais deixam adivinhar contas dos outros (BOLA/IDOR, OWASP API #1). |
| Condição de corrida | `lock` no repositório | `Saldo += valor` são 3 passos. Sem trava, depósitos simultâneos se perdem. Testamos 100 depósitos em paralelo e o saldo bateu. |
| Interface + injeção de dependência | Repositório | Na etapa 2 trocamos memória por PostgreSQL mudando uma linha. |

## Testando

Com a API rodando, abra `http://localhost:5080/scalar` (ou use o arquivo `CarteiraDigital.Api.http`):

1. Abra uma conta com o CPF de teste `529.982.247-25`. Status **201**, CPF volta mascarado.
2. Tente abrir outra com o mesmo CPF: **409**.
3. Tente o CPF `111.111.111-11`: **400**.
4. Mande `"saldo": 1000000` junto na criação: a conta nasce com **0** mesmo assim.
5. Deposite `150.75` e veja o saldo. Tente `-5` e `60000`: **400**.

## Desafios pra você fazer sozinho

1. **Saque:** crie `POST /api/contas/{id}/saques`. Não pode sacar mais que o saldo: devolva **422 Unprocessable Entity** com uma mensagem clara. Lembre do `lock`.
2. **Bloquear conta:** adicione `Ativa` (bool) na conta e a rota `POST /api/contas/{id}/bloqueio`. Conta bloqueada não recebe depósito nem saque.
3. **Pergunta de entrevista:** explique com suas palavras, num comentário no código, por que o `lock` é necessário no `Depositar` e o que aconteceria sem ele.

Quando terminar, faça commit e me avise. Eu reviso com você.

## Perguntas pra fixar

- Por que o depósito é `POST` e não `PUT`?
- Qual a diferença entre 400, 409 e 422?
- O que muda se o repositório for `AddScoped` em vez de `AddSingleton`?
- Por que guardar o CPF só com números?
