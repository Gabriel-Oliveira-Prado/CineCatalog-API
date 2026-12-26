# Estrutura e arquitetura da CineCatalog API

Este documento descreve a organização atual do backend. A solução aplica DDD e arquitetura hexagonal: as regras e invariantes ficam no núcleo da API, enquanto HTTP, SQL Server, JWT, BCrypt e TMDb são detalhes conectados por portas e adaptadores.

## Perfis sociais e eventos internos

O controlador `ProfilesController` depende da porta de leitura `ISocialProfiles`. O adaptador SQL `SocialProfiles` projeta apenas os campos públicos e aplica a preferência de favoritos na consulta. Em `Infrastructure/Messaging`, o interceptor e o publicador de outbox implementam a integração Kafka opcional sem dependências do broker no domínio ou na leitura de perfis.

## Visão geral da solução

```text
CineCatalog-API/
├── CineCatalog API/                 # Host ASP.NET Core e adaptadores HTTP de entrada
├── src/
│   ├── CineCatalog.Domain/          # Modelo e regras de domínio
│   ├── CineCatalog.Application/     # Casos de uso e portas
│   └── CineCatalog.Infrastructure/  # Adaptadores de saída
├── CineCatalog.Tests/               # Testes unitários, de integração e de arquitetura
├── docs/                            # Recursos da documentação
├── CineCatalog API.slnx
├── docker-compose.yml
└── README.md
```

Os projetos respeitam esta direção de dependência:

```text
CineCatalog.Domain          -> nenhuma camada da solução
CineCatalog.Application     -> CineCatalog.Domain
CineCatalog.Infrastructure  -> CineCatalog.Application + CineCatalog.Domain
CineCatalog API             -> CineCatalog.Application + CineCatalog.Infrastructure
```

O projeto `CineCatalog.Tests/Architecture/ArchitectureTests.cs` protege essas restrições. O domínio também é verificado para depender somente das bibliotecas-base do .NET.

## `src/CineCatalog.Domain`

É o centro do modelo DDD. Não referencia ASP.NET Core, Entity Framework Core, bibliotecas de autenticação ou clientes HTTP. Construtores e setters das entidades são privados; mudanças relevantes passam por fábricas e métodos de domínio.

### Entidades e limites de agregado

- `Movie` é a raiz do agregado de catálogo. Cria filmes manuais ou importados, troca metadados, gêneros e catálogo de streaming e controla todo o ciclo de vida de `Review`. Ao adicionar, editar ou remover uma avaliação, recalcula `AverageRating` e `ReviewsCount` no mesmo agregado.
- `Review` é criada e alterada internamente por `Movie`. Ela protege autoria, nota e comentário; não possui fluxo de escrita independente.
- `User` concentra cadastro, alteração de perfil e senha, início, validação e revogação da sessão. O token de renovação bruto nunca integra o estado do agregado: é armazenado somente o digest.
- `Genre` protege criação e renomeação do gênero.
- `Favorite` representa a associação entre usuário e filme e exige identificadores válidos. A aplicação verifica existência e duplicidade, e o banco usa a chave composta `(UserId, MovieId)`.

### Value objects

- `EmailAddress`: normaliza o e-mail para minúsculas e valida seu formato.
- `ReviewScore`: representa exclusivamente notas inteiras de **1 a 6** (F, D, C, B, A, S).
- `MovieMetadata`: normaliza e valida metadados manuais e externos, incluindo limites, ano, duração e URLs HTTP/HTTPS.
- `StreamingCatalog` e `StreamingOffer`: normalizam, agrupam e ordenam ofertas de streaming sem expor JSON ou detalhes do provedor ao domínio.

### Exceções de domínio

`DomainException` é a base de erros de regra de negócio. As especializações representam validação, avaliação duplicada, avaliação inexistente, violação de autoria e usuário inativo. O adaptador HTTP converte esses erros em respostas adequadas.

## `src/CineCatalog.Application`

Orquestra os casos de uso. A camada conhece o domínio, mas não conhece EF Core, SQL Server, TMDb, BCrypt, JWT nem o projeto Web API.

### Portas de entrada (`Interfaces`)

São os contratos chamados pelos controllers:

- `IAuthService`
- `IMovieService`
- `IGenreService`
- `IFavoriteService`
- `IMovieCatalogSyncService`

As implementações ficam em `Services` e coordenam agregados, portas de saída e transações:

- `AuthService`: cadastro, login, rotação de sessão, logout, perfil, senha e exclusão de conta.
- `MovieService`: catálogo paginado, criação e edição de filmes e comandos de avaliação executados por meio do agregado `Movie`.
- `BrowseCatalog`: normaliza a pesquisa, coordena a atualização das ofertas e só aplica a nota do visitante depois da leitura dos dados compartilhados.
- `MovieDiscoveryService`: combina sugestões locais e externas, resolve referências, franquias e títulos semelhantes.
- `MovieCreditsService`: lê elenco e direção juntos e preserva o elenco local quando o provedor está indisponível.
- `PlaylistService`: coordena criação, cópia e renomeação. `IPlaylistRepository` filtra as listas do titular ou as publicadas por contas ativas. `MovieList` valida o nome e cria uma cópia privada com a ordem original.
- `GenreService`: ciclo de vida de gêneros com detecção de duplicidade.
- `FavoriteService`: inclusão, remoção e consulta de favoritos.
- `MovieCatalogSyncService`: política local-first, importação sob demanda, filmes em alta e disponibilidade de streaming sem depender diretamente do TMDb.

### Portas de saída (`Ports`)

| Porta | Responsabilidade |
|---|---|
| `IMovieRepository`, `IUserRepository`, `IGenreRepository`, `IFavoriteRepository` | Persistir e consultar agregados e entidades |
| `IReviewRepository` | Consultar avaliações; escritas passam pela raiz `Movie` |
| `IUnitOfWork` | Confirmar uma unidade de trabalho |
| `IExternalMovieCatalog` | Consultar qualquer catálogo externo por modelos neutros de provedor |
| `IPasswordHasher` | Criar e verificar hashes de senha |
| `IAccessTokenIssuer` | Emitir tokens de acesso |
| `IRefreshTokenGenerator` | Gerar tokens opacos de renovação |
| `ITokenDigest` | Calcular o digest persistido do token de renovação |
| `IClock` | Fornecer o horário UTC sem acoplar casos de uso ao relógio do sistema |

`IExternalMovieCatalog` funciona como camada anticorrupção: a aplicação recebe `ExternalMovieReference`, `ExternalMovieDetails` e modelos neutros de streaming, sem DTOs ou nomes específicos do TMDb.

### Outros componentes

- `DTOs`: contratos HTTP de autenticação, filmes, gêneros, avaliações, streaming e paginação.
- `Validators`: validação de borda com FluentValidation. As invariantes essenciais também existem no domínio.
- `Mappings/EntityMapper.cs`: tradução explícita entre entidades e DTOs de resposta.
- `Models/AuthSessionOptions.cs` e `Models/CatalogSyncPolicy.cs`: prazos de sessão e limites de importação.
- `Exceptions`: erros de aplicação, como recurso não encontrado, conflito, acesso proibido e indisponibilidade do catálogo externo.
- `DependencyInjection.cs`: registra casos de uso e validadores, sem registrar adaptadores externos.

## `src/CineCatalog.Infrastructure`

Contém os adaptadores secundários que implementam as portas de saída da aplicação.

### Persistência (`Data` e `Repositories`)

- `CineCatalogDbContext` implementa `IUnitOfWork` e expõe os conjuntos do EF Core.
- `Data/Configurations` contém mapeamentos, índices, conversões e relacionamentos. Entre as garantias persistidas estão e-mail único, catálogo externo único, uma avaliação por usuário/filme e favorito com chave composta.
- `Data/Converters/StreamingCatalogJsonCodec.cs` converte `StreamingCatalog` para a coluna JSON legada sem levar essa preocupação ao domínio.
- `Repositories` implementa as portas definidas em `Application/Ports` usando EF Core e SQL Server.
- `Migrations` pertence à infraestrutura, junto do modelo de persistência.

`Data/Seed/DbInitializer.cs` executa `MigrateAsync()` e cria os gêneros iniciais somente quando a tabela ainda não contém gêneros. A rotina é idempotente e **não apaga, recria nem limpa dados existentes**.

### Segurança (`Security`)

- `PasswordHasher`: adaptador BCrypt de `IPasswordHasher`.
- `TokenService`: implementa emissão de JWT e geração criptográfica do refresh token.
- `JwtTokenOptions`: snapshot imutável compartilhado pela emissão e pela validação do JWT.
- `TokenDigest`: persiste somente o hash SHA-256 do refresh token.
- `AuthClaimNames` e `AuthCookieNames`: nomes compartilhados pelo adaptador JWT.

A autenticação aceita JWT pelo header `Authorization: Bearer` ou pelo cookie seguro de acesso. Durante a validação, o hash de sessão incluído no token também é conferido contra a sessão ativa do usuário.

### Catálogo externo (`ExternalServices/Tmdb`)

- `TmdbClient` é o adaptador de `IExternalMovieCatalog` e a camada anticorrupção do TMDb.
- `ExternalServices/Tmdb/Contracts/` contém os contratos do provedor, um por arquivo. Os nomes JSON externos não atravessam a porta da aplicação.
- `TmdbSettings` contém URL, credencial do **serviço externo**, URL de imagens e região.
- `TmdbHttpClientBuilderExtensions` e `TmdbResilienceSettings` configuram fallback, circuit breaker e timeout com Polly.

O cliente limita respostas JSON a 2 MB, limita profundidade de desserialização e traduz `snake_case` e dados específicos do TMDb para modelos neutros.

### Composição da infraestrutura

`DependencyInjection.cs` associa cada porta ao adaptador correspondente, configura o `DbContext`, o cliente HTTP resiliente e autenticação/autorização JWT. `SystemClock` implementa `IClock`.

## `CineCatalog API`

É o adaptador primário HTTP e o composition root da aplicação.

### Controllers

- `AuthController`: cadastro, sessão por cookies seguros, refresh, logout, perfil, senha e exclusão da conta.
- `MoviesController`, `DiscoveryController` e `CastController`: recebem filtros, identificadores e a identidade da sessão. A escolha entre fontes de dados pertence à aplicação.
- `GenresController`: CRUD de gêneros.
- `FavoritesController`: favoritos do usuário autenticado.

Os controllers validam a entrada, extraem o usuário autenticado e delegam aos casos de uso. Regras como faixa da nota, autoria da avaliação, recálculo da média e validade da sessão permanecem no núcleo.

### Pipeline e inicialização

- `Program.cs` registra Application e Infrastructure, CORS, limitador das rotas de autenticação, Swagger, autenticação e autorização.
- `Middlewares/GlobalExceptionMiddleware.cs` converte exceções de domínio e aplicação em `ProblemDetails` sem expor stack trace na resposta.
- `Extensions/SwaggerConfiguration.cs` configura a documentação OpenAPI e o esquema JWT Bearer.
- `Filters/RequiresScreenAttribute.cs` confere a permissão e, nas rotas administrativas, o nível da conta. A validação de propriedade da lista ou da avaliação continua separada.
- `appsettings*.json` contém configuração não secreta; segredos devem vir de User Secrets ou variáveis de ambiente.
- `Properties/launchSettings.json` define `http://localhost:5298` e `https://localhost:7205` para desenvolvimento.

Antes de aceitar tráfego, exceto no ambiente `Testing`, o host tenta aplicar migrações e executar o seed idempotente. Falhas são registradas; não há rotina de limpeza de banco na inicialização.

## Contratos e fluxo dos dados

Cada arquivo de contrato descreve uma entrada ou uma saída. Um DTO transporta dados entre camadas. A entidade de domínio decide se uma mudança é válida.

| Operação | Origem e destino |
|---|---|
| Login | `UserLoginRequest` recebe e-mail e senha. O serviço retorna `TokenResponse` internamente. O controlador grava os cookies HttpOnly e entrega apenas os vencimentos em `SessionResponse`. |
| Catálogo | `MovieQueryParameters` recebe os filtros. `DTOs/Pagination/PagedResult<T>` reúne itens, número, tamanho e total. O tipo de cada item é o `T`: no catálogo é `MovieResponse`. |
| Ficha | `MovieDetailResponse` contém os totais públicos, sem texto ou nota pessoal. O campo legado `reviews` permanece vazio. |
| Avaliações | `ReviewPage` envia `items` e `nextCursor`. Só a primeira página busca a avaliação da conta em `viewerReview`; a coleção não a duplica. O cursor não concede permissões. |
| Playlists | Os contratos em `CineCatalog API/Contracts/Playlists` recebem apenas os dados de cada ação. O dono vem da sessão, e a ordem traz a versão que o usuário viu. |
| Administração | `AdminPage<T>` traz até 12 itens e `hasMore`. A pesquisa por nome projeta `CommentAuthor`; a tela só pede `AdminComment` depois de selecionar o autor. |

Na exclusão de conta, o repositório carrega até 100 filmes por consulta, com as avaliações do titular. O agregado ajusta a média e a quantidade. O EF mantém as mudanças rastreadas até a confirmação única; o lote limita a leitura de cada consulta, não a memória da transação inteira.

### Fluxo hexagonal de exemplo

Ao criar uma avaliação:

```text
HTTP POST /api/Movies/{id}/reviews
  -> MoviesController (adaptador de entrada)
  -> IMovieService / MovieService (porta e caso de uso)
  -> IMovieRepository (porta de saída)
  -> Movie.AddReview(...) (regra do agregado)
  -> IUnitOfWork (porta de saída)
  -> CineCatalogDbContext (adaptador EF Core)
```

Trocar SQL Server, BCrypt, o emissor JWT ou TMDb exige um novo adaptador para a mesma porta; os agregados e casos de uso não precisam conhecer a tecnologia substituta.

## Testes

- `Architecture/ArchitectureTests.cs`: direção das dependências, construtores dos controladores e separação dos contratos HTTP.
- `Domain`: invariantes, atomicidade dos mutadores, value objects e paginação.
- `Services`: casos de uso e regras exercitadas com portas simuladas.
- `Persistence/DomainPersistenceTests.cs`: materialização do modelo rico e concorrência com SQLite.
- `ExternalServices/TmdbClientTests.cs`: tradução do contrato TMDb e resiliência.
- `Controllers` e `Integration`: cookies, autenticação e integração HTTP.
