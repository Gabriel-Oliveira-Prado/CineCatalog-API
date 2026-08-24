<div align="center">

![CineCatalog API](docs/banner.svg)

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)](https://learn.microsoft.com/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-LocalDB%20%7C%20Docker-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Redis](https://img.shields.io/badge/Redis-Cache--aside-DC382D?logo=redis&logoColor=white)](https://redis.io/)
[![Docker](https://img.shields.io/badge/Docker-ready-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)
[![Kubernetes](https://img.shields.io/badge/Kubernetes-manifests-326CE5?logo=kubernetes&logoColor=white)](https://kubernetes.io/)
[![Swagger](https://img.shields.io/badge/OpenAPI-Swagger-85EA2D?logo=swagger&logoColor=black)](https://swagger.io/)
[![CI](https://github.com/Gabriel-Oliveira-Prado/CineCatalog-API/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/Gabriel-Oliveira-Prado/CineCatalog-API/actions/workflows/ci.yml)

**API REST para catálogo de filmes, avaliações, favoritos e autenticação, construída em ASP.NET Core 8 com Clean Architecture.**

</div>

---

## Índice

- [Visão geral](#visão-geral)
- [Arquitetura](#arquitetura)
- [Funcionalidades](#funcionalidades)
- [Autenticação e segurança](#autenticação-e-segurança)
- [Modelo de dados](#modelo-de-dados)
- [Endpoints](#endpoints)
- [Cache, resiliência e idempotência](#cache-resiliência-e-idempotência)
- [Health checks](#health-checks)
- [Como executar](#como-executar)
- [Configuração](#configuração)
- [Docker e Kubernetes](#docker-e-kubernetes)
- [Testes](#testes)
- [CineCatalog.SDK](#cinecatalogsdk)
- [Estrutura de pastas](#estrutura-de-pastas)
- [Projetos relacionados](#projetos-relacionados)
- [Licença](#licença)

---

## Visão geral

A **CineCatalog API** é o backend do projeto CineCatalog: um catálogo de filmes onde usuários se cadastram, avaliam títulos, marcam favoritos e consultam onde assistir a cada filme no Brasil. A base local de filmes é enriquecida sob demanda pela **API pública do TMDb** (The Movie Database), com uma estratégia *cache-aside* que evita bater na API externa quando o dado já existe localmente.

O projeto foi construído para ir além de um CRUD simples e explorar decisões de engenharia usadas em APIs de produção:

- **Clean/Onion Architecture** com separação clara de Domain, Application, Infrastructure e Controllers;
- **Autenticação híbrida**: JWT Bearer para usuários da SPA e API Keys para integrações máquina-a-máquina;
- **Cache distribuído com Redis**, com *fallback* automático quando o Redis está indisponível;
- **Resiliência com Polly** (fallback, circuit breaker e timeout) nas chamadas ao TMDb;
- **Newtonsoft.Json** para desserializar os contratos JSON recebidos do TMDb;
- **Idempotência** em métodos de escrita via header `Idempotency-Key`;
- **Rate limiting** diferenciado por IP e por API Key;
- **Health checks** prontos para orquestração (`/health/live` e `/health/ready` para Kubernetes);
- **Erros padronizados** no formato RFC 7807 (`application/problem+json`);
- **SDK cliente em .NET** (`CineCatalog.SDK`) para consumir a API de forma tipada.

> Este produto usa a API do TMDb, mas não é endossado ou certificado pelo TMDb.

---

## Arquitetura

A solução separa responsabilidades em quatro camadas, seguindo o fluxo de dependência do Clean Architecture (as camadas internas não conhecem as externas):

```mermaid
flowchart TB
    subgraph Clients["Consumidores"]
        WEB[CineCatalog.Web - React SPA]
        SDK[CineCatalog.SDK - Cliente .NET]
        SWAGGER[Swagger UI]
    end

    subgraph API["CineCatalog API"]
        direction TB
        MW["Middlewares<br/>GlobalException · Idempotency · RateLimiter"]
        CTRL["Controllers<br/>Auth · Movies · Genres · Favorites · ApiKeys"]
        APP["Application<br/>Services · DTOs · FluentValidation · mapeamento explícito"]
        DOM["Domain<br/>Entities · Interfaces (contratos)"]
        INFRA["Infrastructure<br/>EF Core Repositories · Security · TmdbClient"]

        MW --> CTRL --> APP
        APP --> DOM
        APP -.implementa.-> INFRA
        INFRA -.implementa.-> DOM
    end

    subgraph External["Recursos externos"]
        DB[(SQL Server)]
        CACHE[(Redis)]
        TMDB[[TMDb API]]
    end

    WEB -->|HTTPS / JSON| MW
    SDK -->|HTTPS / JSON| MW
    SWAGGER -->|HTTPS / JSON| MW

    INFRA --> DB
    INFRA --> CACHE
    INFRA -->|Polly: fallback + circuit breaker + timeout| TMDB
```

**Por camada:**

| Camada | Responsabilidade | Principais pastas/arquivos |
|---|---|---|
| **Domain** | Entidades e contratos, sem dependência de frameworks | `Domain/Entities`, `Domain/Interfaces` |
| **Application** | Casos de uso, DTOs, validação (FluentValidation) e mapeamento explícito | `Application/Services`, `Application/DTOs`, `Application/Validators`, `Application/Mappings` |
| **Infrastructure** | Acesso a dados (EF Core), segurança (BCrypt/JWT), integração TMDb | `Infrastructure/Data`, `Infrastructure/Security`, `Infrastructure/ExternalServices/Tmdb` |
| **Controllers** | Pontos de entrada HTTP, sem lógica de negócio | `Controllers/*.cs` |
| **Middlewares** | Cross-cutting: exceções, idempotência, rate limit | `Middlewares/*.cs` |

Uma descrição arquivo a arquivo, mais granular, está em [`API_STRUCTURE.md`](API_STRUCTURE.md).

---

## Funcionalidades

- **Catálogo paginado** de filmes com busca textual, filtros (gênero, diretor, ano, nota mínima, duração mínima) e ordenação configurável.
- **Sincronização sob demanda com o TMDb**: se a busca local não encontra resultados suficientes, a API consulta e importa filmes automaticamente do TMDb (`MovieCatalogSyncService`).
- **Filmes em alta** (`/trending`) direto da API do TMDb.
- **Avaliações (reviews)**: nota de 1 a 10 + comentário; um usuário só pode avaliar o mesmo filme uma vez; apenas o autor edita ou remove sua avaliação.
- **Favoritos** por usuário autenticado.
- **"Onde assistir" no Brasil**: assinatura, grátis, anúncios, aluguel e compra. A consulta é feita sob demanda, em uma rota separada, para não atrasar o carregamento da lista de filmes.
- **Autenticação completa**: cadastro, login, refresh token, troca de senha, edição de perfil e exclusão de conta.
- **Chaves de API por usuário** (`cc_live_...`) para acesso máquina-a-máquina, com revogação e renovação de validade.

---

## Autenticação e segurança

A API aceita **dois esquemas de autenticação simultâneos**, escolhidos automaticamente por um `SmartScheme` de acordo com os headers da requisição:

```mermaid
flowchart LR
    REQ[Requisição recebida] --> CHK{Contém header<br/>X-Api-Key?}
    CHK -->|Sim| AK["ApiKeyAuthenticationHandler<br/>hash SHA-256 → busca no banco"]
    CHK -->|Não| JWT["JwtBearerHandler<br/>valida assinatura, issuer, audience e expiração"]
    AK --> OK[ClaimsPrincipal autenticado]
    JWT --> OK
```

**Fluxo de login e renovação (JWT):**

```mermaid
sequenceDiagram
    participant U as Usuário
    participant W as Frontend / SDK
    participant A as CineCatalog API
    participant DB as SQL Server

    U->>W: e-mail + senha
    W->>A: POST /api/Auth/login
    A->>DB: valida hash da senha (BCrypt)
    DB-->>A: usuário válido
    A-->>W: 200 OK { accessToken (15 min), refreshToken (7 dias) }

    Note over W,A: accessToken expira
    W->>A: POST /api/Auth/refresh { accessToken, refreshToken }
    A->>DB: confere refreshToken salvo e sua validade
    A-->>W: novo par accessToken + refreshToken (rotacionado)
```

**Mecanismos de proteção implementados:**

| Mecanismo | Implementação |
|---|---|
| Hash de senha | BCrypt (`PasswordHasher`) |
| Hash de API Key | SHA-256; apenas o valor bruto (`cc_live_...`) é exibido uma única vez na criação, o banco guarda só o hash e um prefixo para identificação |
| Token de acesso | JWT assinado (HMAC), expira em 15 minutos |
| Token de renovação | Opaco, expira em 7 dias, **rotacionado a cada uso** |
| Rate limiting de autenticação | 5 requisições/minuto por IP em `/register` e `/login` |
| Rate limiting geral | 100 requisições/minuto por IP ou por API Key |
| Erros | RFC 7807 `application/problem+json`, sem vazar stack trace |
| Segredos sensíveis (TMDb) | Nunca versionados; carregados via [.NET User Secrets](#configuração) em desenvolvimento e variáveis de ambiente/Secrets em produção |

> **Boas práticas de configuração:** `Jwt:Key`, strings de conexão e a API Key do TMDb **nunca devem ser commitadas em texto puro**. Em desenvolvimento, use `dotnet user-secrets`; em produção/Kubernetes, injete tudo via variáveis de ambiente ou `Secret` (veja [Configuração](#configuração) e [Docker e Kubernetes](#docker-e-kubernetes)). Se qualquer segredo for commitado por engano, trate-o como comprometido e gere um novo imediatamente. O valor permanece acessível no histórico do Git, mesmo que o commit seja removido, a menos que a história seja reescrita.

---

## Modelo de dados

```mermaid
erDiagram
    USER ||--o{ REVIEW : escreve
    USER ||--o{ FAVORITE : marca
    USER ||--o{ APIKEY : possui
    MOVIE ||--o{ REVIEW : recebe
    MOVIE ||--o{ FAVORITE : "é favoritado em"
    MOVIE }o--o{ GENRE : pertence_a

    USER {
        guid Id
        string Name
        string Email
        string PasswordHash
        string RefreshToken
        datetime RefreshTokenExpiry
        bool IsActive
    }
    MOVIE {
        guid Id
        string Title
        string Director
        string Cast
        int ReleaseYear
        int DurationMinutes
        string Rating
        string ImageUrl
        string TrailerUrl
        string StreamingPlatforms
    }
    GENRE {
        guid Id
        string Name
    }
    REVIEW {
        guid Id
        guid UserId
        guid MovieId
        int Rating
        string Comment
    }
    FAVORITE {
        guid UserId
        guid MovieId
    }
    APIKEY {
        guid Id
        guid UserId
        string Name
        string KeyPrefix
        string KeyHash
        datetime ExpiresAt
        bool IsRevoked
    }
```

---

## Endpoints

Base local padrão: `http://localhost:5298`. Documentação interativa completa em `/swagger` (Development e Staging).

### Auth: `api/Auth`

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/register` | Pública (rate limited) | Cadastra um novo usuário |
| `POST` | `/login` | Pública (rate limited) | Autentica e retorna `accessToken` + `refreshToken` |
| `POST` | `/refresh` | Pública | Renova o par de tokens a partir de um refresh token válido |
| `GET` | `/me` | JWT | Retorna o perfil do usuário autenticado |
| `PUT` | `/me` | JWT | Atualiza nome, e-mail e avatar |
| `PUT` | `/change-password` | JWT | Altera a senha do usuário autenticado |
| `DELETE` | `/me` | JWT | Exclui a conta do usuário autenticado |

### Movies: `api/Movies`

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `GET` | `/` | Pública | Lista paginada, com busca, filtros e ordenação (ver parâmetros abaixo) |
| `GET` | `/trending` | Pública | Filmes em alta na semana, via TMDb |
| `GET` | `/{id}` | Pública | Detalhes completos, incluindo avaliações |
| `GET` | `/{id}/streaming-platforms` | Pública | Onde assistir no Brasil (assinatura, grátis, anúncios, aluguel, compra) |
| `POST` | `/` | JWT | Cadastra um filme manualmente |
| `PUT` | `/{id}` | JWT | Atualiza um filme |
| `DELETE` | `/{id}` | JWT | Remove um filme |
| `POST` | `/{id}/reviews` | JWT | Adiciona uma avaliação (nota 1–10 + comentário) |
| `GET` | `/{id}/reviews` | Pública | Lista as avaliações de um filme |
| `PUT` | `/{id}/reviews/{reviewId}` | JWT (autor) | Atualiza uma avaliação própria |
| `DELETE` | `/{id}/reviews/{reviewId}` | JWT (autor) | Remove uma avaliação própria |

**Parâmetros de consulta em `GET /api/Movies`:**

| Parâmetro | Tipo | Descrição |
|---|---|---|
| `Search` | string | Busca por título; se o catálogo local não tiver resultado suficiente, aciona busca complementar no TMDb |
| `Genre` | string | Filtra por gênero |
| `Director` | string | Filtra por diretor |
| `ReleaseYear` | int | Filtra por ano de lançamento |
| `MinRating` | double | Nota média mínima |
| `MinDuration` | int | Duração mínima em minutos |
| `PageNumber` | int | Página atual (padrão `1`) |
| `PageSize` | int | Itens por página (padrão `10`, **máximo 50**) |
| `SortBy` | string | Campo de ordenação (padrão `Title`) |
| `IsDescending` | bool | Inverte a ordenação (padrão `false`) |

### Genres: `api/Genres`

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `GET` | `/` | Pública | Lista todos os gêneros |
| `GET` | `/{id}` | Pública | Detalhe de um gênero |
| `POST` | `/` | JWT | Cria um gênero |
| `PUT` | `/{id}` | JWT | Atualiza um gênero |
| `DELETE` | `/{id}` | JWT | Remove um gênero |

### Favorites: `api/Favorites`

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `GET` | `/` | JWT | Lista os favoritos do usuário autenticado |
| `POST` | `/{movieId}` | JWT | Adiciona um filme aos favoritos |
| `DELETE` | `/{movieId}` | JWT | Remove um filme dos favoritos |

### API Keys: `api/v1/ApiKeys`

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/` | JWT | Gera uma nova API Key (`cc_live_...`); o valor bruto só aparece nesta resposta |
| `GET` | `/` | JWT | Lista as chaves do usuário (sem expor o valor bruto) |
| `DELETE` | `/{id}/revoke` | JWT | Revoga uma chave imediatamente |
| `POST` | `/{id}/renew` | JWT | Estende a validade de uma chave ativa |

### Health: `/health`

| Rota | Uso |
|---|---|
| `GET /health` | Status detalhado de todos os checks (DB, Redis, TMDb) em JSON |
| `GET /health/live` | Liveness probe (Kubernetes) |
| `GET /health/ready` | Readiness probe. Falha se DB, Redis ou TMDb estiverem indisponíveis |

---

## Cache, resiliência e idempotência

- **Cache-aside com Redis**: a API busca primeiro no banco local; só consulta o TMDb quando necessário, reduzindo latência e uso de cota da API externa. Se o Redis estiver fora do ar, o `RedisHealthCheck` reporta `Degraded` e a aplicação segue funcionando (a chamada de cache falha de forma isolada, sem derrubar a requisição).
- **Resiliência com Polly** em todas as chamadas HTTP ao TMDb: timeout por requisição, circuit breaker para interromper chamadas durante falhas repetidas e fallback controlado para preservar o funcionamento do catálogo.
- **Leitura segura do JSON externo** com Newtonsoft.Json: contratos tipados com `JsonProperty`, profundidade limitada e respostas do TMDb limitadas a 2 MB.
- **Idempotência**: qualquer requisição de escrita (`POST`/`PUT`/`PATCH`/`DELETE`) enviada com o header `Idempotency-Key` tem sua resposta cacheada por 24h. Reenvios com a mesma chave retornam a resposta original (`X-Cache-Lookup: HIT-Idempotent`) em vez de reprocessar a operação. Isso é importante para clientes que reenviam requisições após timeout de rede.
- **Rate limiting em duas camadas**: um limitador dedicado e mais restritivo para `register`/`login` (5/min por IP) e um limitador global (100/min, por API Key quando presente, senão por IP).

---

## Health checks

Os três endpoints de saúde foram desenhados para orquestração em Kubernetes:

- `/health/live` não verifica dependências externas. Apenas confirma que o processo está de pé (usado pelo `livenessProbe`).
- `/health/ready` verifica banco de dados, Redis e TMDb, todos marcados com a tag `ready` (usado pelo `readinessProbe`, evitando que o pod receba tráfego antes de estar pronto).
- `/health` retorna o relatório completo, com nome, status e duração de cada check. É útil para dashboards e depuração manual.

---

## Como executar

### Pré-requisitos

- [.NET SDK 8](https://dotnet.microsoft.com/download)
- SQL Server ou LocalDB (ou Docker, veja abaixo)
- Redis (opcional em desenvolvimento; a aplicação sobe mesmo sem ele, com o cache degradado)
- Uma chave da [API do TMDb](https://www.themoviedb.org/settings/api) (gratuita)

### Passo a passo local

```bash
# 1. Restaurar dependências
dotnet restore

# 2. Configurar a chave do TMDb fora do controle de versão (obrigatório)
dotnet user-secrets set "Tmdb:ApiKey" "sua-chave-aqui" --project "CineCatalog API"

# 3. Rodar
dotnet run --project "CineCatalog API/CineCatalog API.csproj"
```

O Swagger fica disponível em `http://localhost:5298/swagger` (ou na porta exibida pelo `dotnet run`). As migrações do EF Core e o *seed* inicial rodam automaticamente na subida da aplicação (`DbInitializer`).

---

## Configuração

| Chave | Onde definir | Descrição |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `appsettings.{Environment}.json` / variável de ambiente | String de conexão do SQL Server |
| `ConnectionStrings:Redis` | variável de ambiente | Endpoint do Redis (padrão `localhost:6379` se ausente) |
| `Jwt:Key` / `Jwt:Issuer` / `Jwt:Audience` | variável de ambiente / Secret | Configuração do token JWT |
| `Tmdb:ApiKey` | **.NET User Secrets** (dev) ou variável de ambiente/Secret (prod) | Chave/token de leitura da API do TMDb; nunca versionar |
| `Tmdb:Resilience:*` | `appsettings.Development.json` / variável de ambiente | Timeout, limiar do circuit breaker e duração de abertura do circuito |
| `FrontendUrl` | `appsettings.{Environment}.json` | Origem liberada no CORS |

**Obtendo a chave do TMDb:**

1. Crie uma conta gratuita em https://www.themoviedb.org/signup
2. Gere uma API Key (v3) ou um Token de Leitura (v4) em https://www.themoviedb.org/settings/api
3. Configure localmente com User Secrets (nunca cole a chave direto no `appsettings.json`):
   ```bash
   dotnet user-secrets set "Tmdb:ApiKey" "sua-chave-aqui"
   ```

---

## Docker e Kubernetes

### Docker Compose (ambiente completo local)

```bash
docker-compose up --build
```

Sobe três serviços: SQL Server, Redis e a API (portas `8080`/`8081`). As credenciais usadas no `docker-compose.yml` são valores de desenvolvimento. **Troque-as antes de qualquer uso além do seu ambiente local.**

### Kubernetes

Os manifests em [`k8s/`](k8s) descrevem um deployment pronto para escalar horizontalmente:

- **`deployment.yaml`**: 2 réplicas, `livenessProbe`/`readinessProbe` apontando para `/health/live` e `/health/ready`, limites de CPU/memória definidos, e strings de conexão injetadas via `secretKeyRef` (nunca em texto puro no manifest).
- **`hpa.yaml`**: autoscaling entre 2 e 10 réplicas por utilização de CPU (70%) e memória (80%).
- **`service.yaml`**: `ClusterIP` expondo a porta 80 para 8080.

Antes de aplicar, crie o Secret referenciado pelo deployment:

```bash
kubectl create secret generic cinecatalog-secrets \
  --from-literal=db-connection-string="<sua-connection-string>" \
  --from-literal=redis-connection-string="<seu-redis-endpoint>"
```

> Recomenda-se também mover `Jwt:Key` e `Tmdb:ApiKey` para o mesmo `Secret` (hoje herdados do `appsettings.json` base) antes de um deploy real, para que nenhum segredo de produção dependa de um valor presente no código-fonte.

---

## Testes

```bash
dotnet test
```

O projeto `CineCatalog.Tests` cobre as principais regras de negócio dos services e também valida a desserialização Newtonsoft.Json e os comportamentos de fallback, circuit breaker e timeout do cliente TMDb.

---

## CineCatalog.SDK

Um cliente .NET tipado (`CineCatalog.SDK`) para consumir a API sem escrever chamadas HTTP na mão. Útil em testes de integração ou em outros serviços .NET que precisem falar com o CineCatalog.

```csharp
var client = new CineCatalogClient("http://localhost:5298");

// Autenticação por usuário (JWT)
await client.LoginAsync("usuario@email.com", "senha123");

// ...ou por API Key (integrações máquina-a-máquina)
client.SetApiKey("cc_live_...");

var filmes = await client.GetMoviesAsync(search: "matrix", pageSize: 20);
var emAlta = await client.GetTrendingMoviesAsync();
```

---

## Estrutura de pastas

```text
CineCatalog-API/
├── CineCatalog API/          # Projeto principal (Web API)
│   ├── Application/          # Services, DTOs, Validators, Mappings
│   ├── Controllers/          # Auth, Movies, Genres, Favorites, ApiKeys
│   ├── Domain/                # Entities e Interfaces (contratos)
│   ├── Infrastructure/        # EF Core, Repositórios, Segurança, TmdbClient
│   ├── Middlewares/           # GlobalException, Idempotency
│   ├── Extensions/            # DependencyInjection, Swagger, HealthChecks
│   └── Migrations/            # Migrações do EF Core
├── CineCatalog.SDK/           # Cliente .NET tipado para a API
├── CineCatalog.Tests/         # Testes de unidade dos services
├── k8s/                       # Manifests de Deployment, HPA e Service
├── docker-compose.yml
└── Dockerfile
```

Detalhamento arquivo a arquivo em [`API_STRUCTURE.md`](API_STRUCTURE.md).

---

## Projetos relacionados

- [CineCatalog Web](https://github.com/Gabriel-Oliveira-Prado/CineCatalog.Web)

---

## Licença

Distribuído sob a [licença MIT](LICENSE). O uso da API do TMDb continua sujeito aos termos do próprio TMDb.
