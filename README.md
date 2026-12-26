<div align="center">

![Fluxo do CineCatalog: interface, API, catálogo SQL e TMDb](docs/catalog-flow.svg)

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)](https://learn.microsoft.com/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-LocalDB%20%7C%20Docker-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Docker](https://img.shields.io/badge/Docker-ready-2496ED?logo=docker&logoColor=white)](https://www.docker.com/)
[![Swagger](https://img.shields.io/badge/OpenAPI-Swagger-85EA2D?logo=swagger&logoColor=black)](https://swagger.io/)
[![CI](https://github.com/Gabriel-Oliveira-Prado/CineCatalog-API/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Gabriel-Oliveira-Prado/CineCatalog-API/actions/workflows/ci.yml)

**Backend do CineCatalog em ASP.NET Core 8, estruturado com DDD e arquitetura hexagonal.**

<img src="docs/screenshots/filme.jpg" width="100%" alt="Ficha de filme na interface conectada à API pelo Docker Compose" />

A ficha reúne os dados do filme, elenco, notas e comentários. A API também oferece busca por relevância, filtros de streaming por região, recomendações, listas com publicação opcional e um feed de avaliações. O catálogo e as imagens usam dados do TMDB.

A lista privada **Quero assistir** usa `GET /api/watchlist` e `PUT` ou `DELETE /api/watchlist/{movieId}`. A migração `AddWatchlist` cria a tabela da nova lista sem copiar ou alterar os favoritos existentes.

**Perfis sociais:** `GET /api/profiles/me` usa a sessão autenticada para abrir “Meu perfil”. Já `GET /api/profiles/{id}?favoritesPage=1&reviewsPage=1` consulta um perfil público por ID. Ambos retornam nome, avatar, filmes avaliados, notas e comentários. Na página pública, favoritos aparecem apenas se o titular habilitar `shareFavorites` nas preferências (`PUT /api/profiles/me/preferences`). A migração `SocialProfileAndMovieActivity` mantém a opção desligada para contas existentes. E-mail e Quero assistir nunca fazem parte da resposta pública. O parâmetro opcional `grade=1..6` filtra antes da paginação. Não há diretório de pessoas.

### Curadoria e atividade do perfil

- `PUT /api/profiles/me/recommendations` recebe `movieIds`, até oito filmes distintos em ordem de exibição. Uma lista vazia remove a seleção. A publicação é explícita, independente de favoritos; a identidade vem da sessão.
- O tempo estimado soma uma vez cada título avaliado ou favoritado com duração conhecida. A consulta pública não inclui favoritos privados, nem nos totais. O calendário agrega 365 dias no horário de Brasília: ações privadas em `me`, apenas datas das avaliações públicas nos outros perfis.
- `GET /api/profiles/{id}/comments?page=1&oldest=true` ordena pelos mais antigos antes da paginação; por padrão, os mais recentes aparecem primeiro. Cada página devolve até quatro textos.

### Notas em letras

O campo `rating` das avaliações preserva os inteiros anteriores: F=1, D=2, C=3, B=4, A=5. S=6 é a nova nota máxima. Sem avaliações, a média é zero e o filme não pertence a nenhuma letra. No catálogo, `Grade=1` busca somente F e `Grade=6` busca S. A média é arredondada para a letra mais próxima (5,5 é S) antes da paginação. A nota faz parte da chave de cache. No perfil, `grade` filtra pela nota individual, sem arredondamento; o parâmetro anterior `stars` continua aceito.

### Tier list e comparação de notas

`GET /api/profiles/me` e `GET /api/profiles/{id}` retornam `reviews.items` com a nota do titular (`rating`), a média do filme (`averageRating`) e o total de avaliações da comunidade (`reviewsCount`). A média vem do agregado do filme e não depende da página visível nem do filtro do perfil.

Na primeira página sem filtro, `tiers` agrupa as notas usadas, de S a F. Cada grupo tem `rating`, `totalCount` e até oito avaliações recentes em `items`. Para perfis que cabem na primeira página, a API reaproveita os resultados. Nos demais, limita os cartazes por nota no banco e reúne as prévias em uma consulta, sem uma chamada por filme. Assim, uma nota antiga aparece mesmo que não esteja na página mais recente.

Use `?grade=6&reviewsPage=1` para percorrer os filmes com S. Com filtro ou nas páginas seguintes, leia `reviews` em vez de `tiers`. Não é necessária migração do banco.

<img src="docs/screenshots/avaliacao.jpg" width="410" alt="Demonstração com dados fictícios: nota S do perfil e média geral A em 128 avaliações" />

### Playlists, destaques e perfis seguidos

A migração `RenamePlaylistScreen` atualiza apenas o título da tela. Permanecem iguais a chave `lists`, a rota `/listas`, as permissões e os endereços da API.

A migração `PersonalOrderAndHistory` preserva os itens de cada playlist e numera a ordem anterior (título e ID). Filmes novos vão para o fim. Para alterar, leia `orderVersion` em `GET /api/me/lists` e envie `PUT /api/me/lists/{id}/order` com `{"movieIds":["<id2>","<id1>"],"orderVersion":3}`. Informe todos os IDs daquela playlist exatamente uma vez. Só o titular pode ordenar. Se a composição ou a ordem mudou em outra sessão, recarregue a playlist após o 409. A mesma ordem vale para a playlist publicada, sem mudar a visibilidade.

A migração `PublicMovieLists` inicia todas as playlists como privadas. Apenas o titular pode enviar `PUT /api/me/lists/{id}/visibility` com `{"isPublic":true}` ou `false`. O perfil inclui apenas resumos das playlists publicadas. `GET /api/profiles/{id}/lists/{listId}?page=1` consulta os cartazes em páginas de 12, verificando titular, conta ativa e publicação a cada leitura. Essa opção não modifica a privacidade dos favoritos.

A migração `CommunityListsAndSpoilers` adiciona as relações e marca as avaliações anteriores como sem spoiler. Os endpoints abaixo usam a conta autenticada e as permissões da tela correspondente.

| Rota | Uso |
| --- | --- |
| `GET /api/me/lists`, `POST /api/me/lists` | Consultar as próprias playlists ou criar com `{ "name": "Fim de semana" }`. O campo opcional `movieId` inclui o primeiro filme na mesma gravação. |
| `PUT /api/me/lists/{id}`, `DELETE /api/me/lists/{id}` | Renomear ou excluir uma playlist do titular. |
| `PUT /api/me/lists/{id}/movies/{movieId}`, `DELETE` na mesma rota | Incluir ou remover um filme sem alterar os favoritos. |
| `PUT /api/me/highlights` | `movieIds` recebe de zero a quatro favoritos distintos, na ordem de exibição. Remover um favorito também retira seu destaque. O perfil público respeita `shareFavorites`. |
| `GET /api/me/following`, `PUT` ou `DELETE /api/me/following/{authorId}` | Consultar quem você segue, seguir ou deixar de seguir. |
| `GET /api/me/feed?page=1` | Avaliações dos perfis seguidos, em páginas de 12, por data de edição ou publicação. |

Ao criar ou editar uma avaliação, envie `hasSpoiler: true` para que o site oculte o texto até o leitor optar por vê-lo. O conteúdo da avaliação continua público.

Cada perfil traz os quatro comentários mais recentes e `hasMoreComments`. Para continuar, use `GET /api/profiles/{id}/comments?page=2`. O resultado contém `items` e `hasNextPage`, sem depender do filtro de notas dos cartazes.

### Kafka opcional, sem chat

O perfil lê o SQL Server, sem esperar um consumidor. Para integrações internas de estatísticas, inicie o ambiente local com `docker compose -f docker-compose.yml -f compose.kafka.yml up --build` após configurar o ambiente normal. O broker só é acessível na rede do Compose. Sem o segundo arquivo não há captura nem publicação de eventos.

Ao gravar alterações de favoritos ou avaliações com a integração ativa, a API grava também uma notificação por filme na tabela `ActivityOutbox`, na mesma transação. Um worker publica no tópico `cinecatalog.movie-activity.v1`, com chave `movieId`, e remove a pendência após confirmação do broker. A mensagem contém somente `eventId`, `movieId` e `occurredAt`: não contém autor, nota nem comentário. Se o broker cair, a fila permanece no banco. A entrega é **pelo menos uma vez**; consumidores devem deduplicar por `eventId` ou recalcular pelo filme, nunca contar cada entrega como uma nova avaliação. Não é um histórico completo nem existe conversa entre pessoas.

Para observar os eventos, execute `docker compose -f docker-compose.yml -f compose.kafka.yml exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:9092 --topic cinecatalog.movie-activity.v1 --from-beginning`. O overlay de nó único sem TLS é para desenvolvimento, não para exposição pública. O teste de entrega ao broker usa `CINECATALOG_TEST_KAFKA` apontando para um broker dedicado.

Referências: [Apache Kafka: eventos e tópicos](https://kafka.apache.org/quickstart/) e [Transactional Outbox](https://learn.microsoft.com/en-us/azure/architecture/databases/guide/transactional-outbox-cosmos).

**Histórico privado por cursor.** A Web chama `GET /api/me/activity/history?group=films`. Grupos: `films`, `watched`, `comments`, `favorites`, `watchlist` e `reviews`. Use `nextCursor` como parâmetro `cursor` da próxima consulta do mesmo grupo. Quando ele estiver ausente ou nulo, terminou. Ao trocar de grupo, comece sem cursor. O titular sempre vem da autenticação. Cada consulta ordena por data e ID decrescentes e lê no máximo 21 linhas para devolver 20, sem `COUNT` ou `OFFSET`. As notas e comentários usam o horário da última edição, ou o da criação. Os índices incluem o titular e as chaves de ordenação.

A rota anterior `GET /api/me/activity?page=1` continua disponível; `POST /api/me/activity/opened/{movieId}` registra a abertura de um filme. Alterações em favoritos, Quero assistir e avaliações entram na mesma transação que a ação; as visitas não dependem de Kafka. A migração recupera datas reais das avaliações e da lista para assistir; não inventa visitas ou datas para favoritos antigos. Os eventos são excluídos com a conta. O índice único de nome normalizado complementa o de e-mail. Se houver nomes conflitantes, a migração é interrompida sem renomear contas automaticamente.

</div>

---

## Índice

- [Visão geral](#visão-geral)
- [Arquitetura](#arquitetura)
- [Modelo de domínio](#modelo-de-domínio)
- [Funcionalidades e regras](#funcionalidades-e-regras)
- [Autenticação e segurança](#autenticação-e-segurança)
- [Administração e comunidade](#administração-e-comunidade)
- [Cache e atualização automática](#cache-e-atualização-automática)
- [Endpoints](#endpoints)
- [Catálogo externo e resiliência](#catálogo-externo-e-resiliência)
- [Banco, migrações e seed](#banco-migrações-e-seed)
- [Como executar](#como-executar)
- [Configuração](#configuração)
- [Docker](#docker)
- [Testes e CI](#testes-e-ci)
- [Estrutura de pastas](#estrutura-de-pastas)

## Visão geral

A CineCatalog API é a fonte das regras de negócio do produto. A SPA React é um cliente: cadastro, sessão, catálogo, avaliações, favoritos, gêneros, importação externa e consistência dos dados são decididos e validados no backend.

O catálogo local usa SQL Server e pode ser enriquecido sob demanda pelo TMDb. A integração externa fica atrás de uma porta neutra, portanto os casos de uso e o domínio não dependem de tipos do TMDb.

Principais características:

- domínio rico, com estado encapsulado, fábricas, comportamentos e value objects;
- portas de entrada para os casos de uso e portas de saída para persistência, segurança, relógio e catálogo externo;
- adaptadores HTTP, EF Core/SQL Server, BCrypt, JWT e TMDb;
- avaliações de **1 a 6**, controladas pelo agregado `Movie`;
- sessão JWT com refresh token rotacionado e armazenado apenas como hash;
- resiliência do cliente TMDb com fallback, circuit breaker e timeout;
- migrações e seed idempotente na inicialização, sem apagar dados.

> Este produto usa a API do TMDb, mas não é endossado ou certificado pelo TMDb.

## Arquitetura

```mermaid
flowchart LR
    CLIENTS["Clientes<br/>CineCatalog.Web · Swagger · HTTP"]

    subgraph PRIMARY["Adaptadores de entrada — CineCatalog API"]
        CTRL["Controllers<br/>Auth · Movies · Genres · Favorites"]
        MW["Pipeline HTTP<br/>exceções · CORS · rate limit · JWT"]
    end

    subgraph CORE["Núcleo"]
        IN["Portas de entrada<br/>IAuthService · IMovieService · ..."]
        APP["Application<br/>casos de uso · DTOs · validação"]
        DOM["Domain<br/>agregados · entidades · value objects · regras"]
        OUT["Portas de saída<br/>repositories · security · clock · external catalog"]
    end

    subgraph SECONDARY["Adaptadores de saída — Infrastructure"]
        EF["EF Core repositories"]
        SEC["BCrypt · JWT · token digest"]
        TMDB["TmdbClient"]
        CLOCK["SystemClock"]
    end

    SQL[(SQL Server)]
    EXT[[TMDb API]]

    CLIENTS --> MW --> CTRL --> IN --> APP --> DOM
    APP --> OUT
    EF -. implementa .-> OUT
    SEC -. implementa .-> OUT
    TMDB -. implementa .-> OUT
    CLOCK -. implementa .-> OUT
    EF --> SQL
    TMDB --> EXT
```

### Direção das dependências

| Projeto | Pode depender de | Responsabilidade |
|---|---|---|
| `CineCatalog.Domain` | bibliotecas-base do .NET | Regras, agregados, entidades, value objects e exceções de domínio |
| `CineCatalog.Application` | `Domain` | Casos de uso, portas, DTOs, validação e políticas da aplicação |
| `CineCatalog.Infrastructure` | `Application` e `Domain` | Implementações de persistência, segurança, relógio e TMDb |
| `CineCatalog API` | `Application` e `Infrastructure` | Controllers, pipeline HTTP e composition root |

Testes de arquitetura verificam automaticamente que `Domain` não referencia camadas externas, `Application` não referencia `Infrastructure`/API e `Infrastructure` não referencia a API.

Os controladores chamam os casos de uso em `Application/Services` ou contratos de leitura. As portas em `Application/Ports` são agrupadas por recurso, e os adaptadores de persistência e de serviços externos ficam em `Infrastructure`. Veja [o mapa de contratos e o fluxo dos dados](API_STRUCTURE.md#contratos-e-fluxo-dos-dados).

## Modelo de domínio

### Agregados e entidades

- `Movie` é a raiz responsável pelos metadados do filme, gêneros, catálogo de streaming e avaliações. Toda escrita de `Review` passa por `Movie`, que garante uma avaliação por usuário, autoria da edição/remoção e recálculo de média e quantidade.
- `User` protege cadastro, perfil, senha e o ciclo de vida da sessão.
- `Genre` protege criação e renomeação.
- `Review` é uma entidade interna ao fluxo de escrita do agregado `Movie`.
- `Favorite` modela a associação única entre usuário e filme.

### Value objects

| Value object | Invariantes principais |
|---|---|
| `ReviewScore` | Inteiro entre **1 e 6**: F = 1, D = 2, C = 3, B = 4, A = 5 e S = 6 |
| `EmailAddress` | E-mail válido, normalizado e limitado |
| `MovieMetadata` | Campos obrigatórios, limites, ano/duração e URLs HTTP/HTTPS |
| `StreamingCatalog` / `StreamingOffer` | Ofertas normalizadas, agrupadas por provedor e ordenadas |

As propriedades das entidades possuem setters privados. Os serviços de aplicação coordenam I/O e transações; regras que precisam permanecer verdadeiras em qualquer entrada vivem no domínio.

## Funcionalidades e regras

- catálogo paginado com busca por texto, filtros de gênero, diretor, ano, nota média e duração;
- ordenação por título, ano, duração, média ou data de criação;
- pesquisa por relevância: combina o acervo local com filmes do catálogo externo, inclusive continuações;
- lista de filmes em alta obtida e importada pelo adaptador externo;
- consulta de disponibilidade de streaming por região, persistindo o catálogo normalizado quando aplicável;
- CRUD autenticado de filmes e gêneros;
- avaliações com nota de **1 a 6** e comentário opcional de até 2.000 caracteres;
- uma avaliação por usuário e filme; somente o autor pode editá-la ou removê-la;
- favoritos exclusivos por usuário e filme;
- cadastro, login, refresh, logout, perfil, troca de senha e exclusão de conta.

## Autenticação e segurança

O esquema da aplicação é JWT Bearer. No fluxo usado pela SPA, login e refresh gravam dois cookies:

- `__Host-CineCatalog.AccessToken`: JWT de acesso;
- `__Host-CineCatalog.RefreshToken`: token opaco de renovação.

Ambos são `HttpOnly`, `Secure`, `SameSite=Strict` e usam `Path=/`. A resposta de login informa apenas as expirações; os valores não são expostos ao JavaScript. O token de acesso também pode ser recebido pelo header `Authorization: Bearer`.

O refresh token é gerado criptograficamente, rotacionado a cada renovação e persistido somente como digest SHA-256. Cada JWT carrega o hash da sessão e, durante sua validação, a API confirma que a sessão ainda está ativa. Logout e troca de senha revogam a sessão atual.

Outras proteções:

- senhas com BCrypt;
- assinatura JWT HMAC-SHA256, validação de issuer, audience, expiração e algoritmo, sem tolerância adicional de relógio;
- chave JWT obrigatória com pelo menos 32 bytes;
- política de autorização autenticada por padrão, com `[AllowAnonymous]` apenas nas rotas públicas;
- limite de 5 requisições por minuto/IP em cadastro, login e refresh;
- CORS para uma origem configurada e com credenciais;
- headers de segurança e remoção do header de servidor;
- erros de domínio/aplicação convertidos em `ProblemDetails`, sem stack trace na resposta.

Como os cookies são `Secure`, use o perfil HTTPS (`https://localhost:7205`) para testar o fluxo de sessão no navegador.

## Administração e comunidade

### Equipe e operações

A migração `DiscoveryAndTeam` mantém os níveis 1 e 2 e adiciona duas funções limitadas. A autorização é conferida no servidor, a cada ação.

| Nível | Permissões |
| --- | --- |
| 1, membro | Sem acesso ao painel |
| 2, administrador | Todas as áreas, incluindo histórico por conta e funções |
| 3, moderação | Denúncias e comentários |
| 4, suporte | Consulta de contas e encerramento de sessões de membros |

Somente administradores podem trocar as funções de membro, moderação e suporte. A troca encerra a sessão. O painel não permite atribuir o nível 2 nem alterar outra conta de nível 2. Em **Contas → Histórico** aparecem ações da conta e sobre a conta.

- **Serviços** verifica API, SQL Server, Meilisearch e TMDB. **Cache** exibe entradas locais, acertos, leituras agrupadas e situação do Redis. Atualizar invalida os dados e solicita uma nova execução dos populares.
- **Tarefas** exibe as agendas do Hangfire, últimas execuções e falhas recentes. Reprocessar cria uma execução da tarefa autorizada, sem aceitar argumentos arbitrários. O painel público do Hangfire continua desativado.
- **Central de erros** agrupa 5xx por rota e status, sem corpo ou parâmetros. Mantém até 100 grupos na instância. Outra ocorrência reabre o grupo resolvido. A visão geral calcula p95 e p99 das últimas 4.096 requisições e volume dos últimos 60 segundos.
- OpenTelemetry instrumenta ASP.NET Core e HttpClient. Para exportar rastreamentos, configure `OTEL_EXPORTER_OTLP_ENDPOINT` no servidor com um coletor OTLP confiável. Sem endereço, não há exportação. Não use endpoints de terceiros sem revisar as políticas de dados.

A migração `AddAccountLevels` registra o nível em `Users.AccessLevel`: **1** para contas comuns (padrão do cadastro) e **2** para administradores. Contas que já tinham permissão explícita para `admin` mantêm o acesso. Não há administrador padrão nem promoção pelo cadastro ou perfil.

Somente um operador do banco deve atribuir o nível 2, após conferir o ID da conta. O painel `/admin` exige conta ativa de equipe. Uma regra de tela pode ocultar o atalho ou negar acesso, mas nunca elevar o nível. Recarregue a página para atualizar o menu.

| Rota | Uso |
| --- | --- |
| GET /api/films/{id} | Ficha sem carregar todas as avaliações. |
| GET /api/films/{id}/reviews | Até quatro avaliações da comunidade por página. A primeira resposta separa a avaliação do visitante em `viewerReview`. Envie `?cursor={nextCursor}` para continuar; se for nulo, a consulta terminou. |
| GET /api/films/{id}/reviews/{reviewId} | Carrega uma conversa pelo comentário de origem. Uma avaliação sem texto não tem conversa. |
| POST /api/reports/{reviewId} | Denúncia autenticada de comentário de terceiro: Spam, Ofensa, Spoiler ou Outro. |
| GET /api/admin/overview | Contas, suspensões, filmes, comentários, denúncias, atividade dos últimos sete dias (UTC), sincronização e métricas. |
| GET /api/admin/overview?compact=true | Só a função autorizada, sem agregações de usuários. |
| GET /api/admin/{section}?page=1&q=An | users, movies e audit exigem dois caracteres ou mais. Busca por prefixo ou ID exato de alvo na auditoria. Em users, filter aceita active, suspended ou admin. |
| GET /api/admin/reports?filter=pending | Fila explícita (pending ou closed), com prefixo opcional. |
| POST /api/admin/operations/refresh | Invalida o cache e retorna invalidated, queued e jobId. A entrada na fila do Hangfire não significa que a sincronização terminou. |
| GET /api/admin/comments/authors?q=Ana&page=1 | Busca por prefixo do nome (mínimo de 2 caracteres); sem texto de comentários ou e-mail. |
| GET /api/admin/comments?userId={id}&page=1 | Apenas daquele autor, em ordem recente, até 12 por página. Sem ID não há leitura de avaliações. |
| PUT /api/admin/users/{id} | Suspender ou reativar uma conta comum. Suspender encerra a sessão e exige um motivo de 3 a 180 caracteres. |
| DELETE /api/admin/users/{id}/session | Encerrar a sessão sem suspender o acesso. |
| PUT /api/admin/movies/{id} | Corrigir a sinopse. |
| PUT /api/admin/reports/{id}/resolve | Arquivar uma denúncia. |
| DELETE /api/admin/comments/{reviewId} | Apagar o texto preservando a nota e encerrando denúncias relacionadas. |

O módulo de administração protege a própria conta e outras contas administrativas. A migração `CatalogRefreshAndAudit` inclui a trilha de auditoria. A alteração e seu evento são gravados no mesmo `SaveChanges`: responsável, operação, ID do alvo, data UTC e motivo quando informado. A trilha não copia o texto removido, credenciais ou tokens. Não inclua dados pessoais no motivo. O histórico começa com a instalação da migração.

As consultas de moderação só acontecem após pesquisa ou seleção explícita. Cada página retorna até 12 itens: o SQL lê um item extra para determinar se há próxima página sem contar a coleção inteira. A visão geral e o cache consultam o resumo a cada minuto. Uma trava por instância agrupa leituras simultâneas dos totais por 30 segundos. O resumo não contém nomes ou comentários e não é gravado no Redis. A API contabiliza requisições, duração média, erros 5xx e respostas 429 por processo. Esses contadores e os do cache recomeçam no reinício; o histórico administrativo e a posição dos populares permanecem no SQL Server.

### Busca inteligente e dados legados

Com as variáveis do Compose básico já configuradas, defina uma chave exclusiva e aleatória de pelo menos 32 caracteres em `CINECATALOG_SEARCH_KEY`, fora do Git. Execute:

```sh
docker compose -p cinecatalog -f docker-compose.yml -f compose.community.yml --profile web up -d --build
```

- Meilisearch fica na rede interna. Hangfire usa o SQL Server, sem dashboard público, e envia lotes de 500 filmes no início e a cada hora. Apenas metadados públicos são indexados. Os resultados são cruzados com o SQL antes da paginação. Se o índice não responder, a consulta local continua disponível. Para execução fora do Compose configure `Search__Url` e `Search__Key` no servidor.
- O site usa apenas os comentários das avaliações. O antigo serviço Comentario não inicia por padrão. Para acessar dados anteriores no volume próprio, use o perfil adicional `--profile comentario`.
- O Compose básico continua disponível sem essas integrações. Em instalações existentes, mantenha o mesmo nome de projeto, volume e credenciais; faça backup antes de migrar.

## Endpoints

Em desenvolvimento com o perfil HTTPS, a base é `https://localhost:7205`. O Swagger está disponível em `/swagger` **somente no ambiente Development**.

### Auth — `/api/Auth`

| Método | Rota | Acesso | Descrição |
|---|---|---|---|
| `POST` | `/register` | Público, limitado | Cadastra um usuário; retorna `201` com o perfil |
| `POST` | `/login` | Público, limitado | Valida credenciais, inicia a sessão em cookies e retorna as expirações |
| `POST` | `/refresh` | Público, limitado | Rotaciona a sessão usando o refresh token HttpOnly |
| `POST` | `/logout` | Público | Revoga a sessão associada ao cookie, remove os cookies e retorna `204` |
| `GET` | `/me` | JWT | Retorna o perfil atual |
| `PUT` | `/me` | JWT | Atualiza nome, e-mail e avatar |
| `PUT` | `/change-password` | JWT | Altera a senha, revoga a sessão e remove os cookies |
| `DELETE` | `/me` | JWT | Exclui a conta e remove os cookies |

### Movies — `/api/Movies`

| Método | Rota | Acesso | Descrição |
|---|---|---|---|
| `GET` | `/` | Público | Lista paginada com busca, filtros e ordenação |
| `GET` | `/trending` | Público | Lê os populares já sincronizados, sem esperar pelo TMDB |
| `GET` | `/{id}` | Público | Retorna detalhes e avaliações do filme |
| `GET` | `/{id}/streaming-platforms` | Público | Ofertas por região, com modalidade, link e fonte. Se a consulta externa falhar, usa as ofertas salvas ou responde 503 quando não houver registros. |
| `POST` | `/` | Admin | Cria manualmente um filme |
| `PUT` | `/{id}` | Admin | Atualiza um filme |
| `DELETE` | `/{id}` | Admin | Remove um filme e retorna `204` |
| `POST` | `/{id}/reviews` | JWT | Adiciona avaliação com nota de **1 a 6** |
| `GET` | `/{id}/reviews` | Público | Mesmo contrato paginado de `/api/films/{id}/reviews`; aceita `cursor` |
| `PUT` | `/{id}/reviews/{reviewId}` | JWT, autor | Atualiza uma avaliação própria |
| `DELETE` | `/{id}/reviews/{reviewId}` | JWT, autor | Remove uma avaliação própria e retorna `204` |

Parâmetros de `GET /api/Movies`:

| Parâmetro | Tipo | Comportamento |
|---|---|---|
| `Search` | `string` | Busca em título, diretor, descrição e sinopse. Aceita parte do título e ignora espaços e hífens; o provedor também oferece o título original. |
| `ProviderId` | `int` | Filtra as ofertas regionais do acervo antes da paginação, inclusive aluguel e compra. Consulte os IDs em `GET /api/movies/platforms`. |
| `Genre` | `string` | Nome exato do gênero, sem diferenciar maiúsculas/minúsculas |
| `Director` | `string` | Trecho do nome do diretor |
| `ReleaseYear` | `int` | Ano exato |
| `Grade` | `int` | Letra da média, de F (1) a S (6) |
| `MinRating` | `double` | Média mínima das avaliações |
| `MinDuration` | `int` | Duração mínima em minutos |
| `PageNumber` | `int` | Página; padrão `1` |
| `PageSize` | `int` | Itens por página; padrão `10`, máximo `50` |
| `SortBy` | `string` | `Relevance` (padrão com busca), `Title` (padrão sem busca), `ReleaseYear`, `DurationMinutes`, `AverageRating` ou `CreatedAt` |
| `IsDescending` | `bool` | Ordem descendente; padrão `false` |

### Genres — `/api/Genres`

| Método | Rota | Acesso | Descrição |
|---|---|---|---|
| `GET` | `/` | Público | Lista gêneros |
| `GET` | `/{id}` | Público | Retorna um gênero |
| `POST` | `/` | Admin | Cria um gênero |
| `PUT` | `/{id}` | Admin | Renomeia um gênero |
| `DELETE` | `/{id}` | Admin | Remove um gênero e retorna `204` |

### Favorites — `/api/Favorites`

| Método | Rota | Acesso | Descrição |
|---|---|---|---|
| `GET` | `/` | JWT | Lista favoritos do usuário atual |
| `POST` | `/{movieId}` | JWT | Adiciona o filme aos favoritos |
| `DELETE` | `/{movieId}` | JWT | Remove o filme dos favoritos |

## Cache e atualização automática

**Em alta** não depende de uma chamada externa para abrir. Na inicialização e a cada 30 minutos, o [Hangfire](https://docs.hangfire.io/en/latest/background-methods/performing-recurrent-tasks.html) executa `RefreshPopularCatalog`, mesmo sem Meilisearch. O serviço consulta os [populares do TMDB](https://developer.themoviedb.org/reference/movie-popular-list), importa os títulos ausentes e publica até 12 posições em `PopularMovies`. Uma estreia entra quando aparecer nessa seleção, não necessariamente no dia do lançamento. A API e o SQL precisam estar em execução, com credenciais válidas do provedor.

Uma falha ou lista vazia preserva o ranking anterior. Se só algumas fichas chegarem, as posições livres são preenchidas com o ranking anterior. Sem nenhuma sincronização, a leitura recorre ao acervo local por quantidade de avaliações e data de cadastro. A hora da última publicação aparece no painel.

### O que fica no cache

A aplicação define as portas `ICatalogCache` e `IPopularCatalog`. A infraestrutura implementa o [cache sob demanda](https://learn.microsoft.com/en-us/azure/architecture/patterns/cache-aside) em memória e o ranking persistente com EF Core. O domínio não depende do provedor nem do agendador.

| Dados reutilizados | Prazo máximo |
| --- | --- |
| Página pública por busca, filtros, ordenação e paginação | 60 segundos |
| Populares e ficha sem comentários | 2 minutos |
| Sugestões externas | 3 minutos |
| IDs de busca, atualização por plataforma e disponibilidade | 10 minutos |
| Franquias e elenco | 6 horas |
| Diretório de plataformas | 12 horas |

1. Na primeira leitura, a API busca os dados. Leituras simultâneas da mesma chave aguardam o primeiro resultado. Exceções não são armazenadas. Listas externas vazias e respostas externas nulas expiram em 20 segundos.
2. Após gravar filmes, gêneros, avaliações ou posições do ranking, a API muda a versão do cache local. Mesmo uma leitura antiga que terminar depois da gravação não alimenta a versão nova. Os dados externos têm prazo próprio.
3. O catálogo consulta notas pessoais apenas para os IDs da página e aplica as notas em cópias. Sessões, recomendações, comentários e perfis não são compartilhados nesse cache.

O cache comporta 512 entradas por processo e usa 128 travas fixas para agrupar leituras. Em múltiplas réplicas a invalidação não se propaga entre processos; use invalidação compartilhada se precisar de consistência imediata. O painel separa acertos, consultas à origem e leituras agrupadas.

### Picos de leitura

O [limitador de concorrência](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-8.0) admite até 48 requisições GET simultâneas em conjunto para `/api/movies` e `/api/films`. Outras 64 podem aguardar em ordem de chegada. Ao esgotar a fila, a API responde 429 com `Retry-After: 3`. O cliente do TMDB limita as conexões por servidor a oito. São valores iniciais por instância: acompanhe latência, 429 e 5xx antes de dimensionar para produção.

### Redis opcional

Para instâncias ligadas ao mesmo banco, configure o mesmo `Cache__Redis` na rede privada. No Compose local, inclua `-f compose.redis.yml` depois de `-f compose.community.yml`. O Redis não publica portas no host. Cada processo conserva o cache em memória; o Redis compartilha dados públicos e a versão de invalidação. O agrupamento de leituras simultâneas é local. Se o Redis falhar, a API pode operar com o cache local. Não reutilize a mesma instância Redis entre bancos distintos.

### Descoberta e histórico

As novas importações usam a sinopse em português do provedor. Ordene por `SortBy=popularity&IsDescending=true` para usar a popularidade registrada na importação e renovada para os filmes em alta. `GET /api/movies/{id}/similar` retorna sugestões ou recorre aos gêneros do acervo local.

O histórico autenticado em `/api/me/searches` aceita GET, POST com `term` e DELETE para limpar as últimas 20 pesquisas. `GET /api/me/watched?page=1` lista assistidos. GET, PUT e DELETE em `/api/me/watched/{id}` consultam, marcam e desmarcam sem alterar notas ou listas. Esses dados são privados.

## Catálogo externo e resiliência

`IExternalMovieCatalog`, definido na Application, expõe busca, tendências, detalhes e streaming em modelos neutros. `TmdbClient`, na Infrastructure, implementa essa porta e mantém os DTOs `snake_case`, URLs e regras específicas do provedor fora do núcleo.

Na busca textual, a aplicação consulta até duas páginas do TMDB e seleciona até 20 referências distintas, mesmo quando já há vários filmes no banco. A ordem de relevância favorece o título exato e pondera popularidade, volume de votos e correspondência do título, com bônus para sequências numeradas. A nota média não mede popularidade. O SQL aplica filtros e ordenação antes da paginação. Se o provedor falhar, a pesquisa continua no catálogo local.

O servidor reutiliza os IDs públicos ordenados por até 10 minutos por termo, sem guardar a página personalizada. Tendências importam até 12 filmes. A ficha externa inclui créditos, vídeos e classificações na mesma requisição, com consulta adicional para trailer em inglês quando necessário.

O pipeline HTTP do TMDb usa:

- timeout configurável;
- circuit breaker por proporção de falhas;
- fallback controlado para falhas transitórias;
- limite de 2 MB e profundidade máxima na leitura do JSON.

O banco local é a fonte persistida do catálogo importado.

## Banco, migrações e seed

O adaptador de persistência usa EF Core 8 e SQL Server. As migrations ficam em `src/CineCatalog.Infrastructure/Migrations`.

Ao iniciar fora do ambiente `Testing`, a API:

1. executa `Database.MigrateAsync()`;
2. verifica se já existem gêneros;
3. insere os gêneros iniciais somente quando a tabela está vazia.

O processo é idempotente e **nunca chama `EnsureDeleted`, não limpa tabelas e não recria o banco**. Se migração ou seed falhar, o erro é registrado pelo host.

Restrições importantes também existem no banco: e-mail único, ID de catálogo externo único quando preenchido, uma avaliação por usuário/filme e favorito com chave composta.

## Como executar

### Pré-requisitos

- [.NET SDK 8](https://dotnet.microsoft.com/download);
- SQL Server. No Windows, a configuração padrão usa LocalDB;
- credencial gratuita do [TMDb](https://www.themoviedb.org/settings/api) para busca, tendências e streaming externos.

### Execução local

Na raiz do repositório:

```powershell
dotnet restore "CineCatalog API/CineCatalog API.csproj"

dotnet user-secrets set "Jwt:Key" "substitua-por-uma-chave-local-segura-com-32-bytes-ou-mais" --project "CineCatalog API/CineCatalog API.csproj"
dotnet user-secrets set "Tmdb:ApiKey" "sua-credencial-tmdb" --project "CineCatalog API/CineCatalog API.csproj"

dotnet run --project "CineCatalog API/CineCatalog API.csproj" --launch-profile https
```

Acesse `https://localhost:7205/swagger`. O certificado HTTPS de desenvolvimento pode exigir confiança local:

```powershell
dotnet dev-certs https --trust
```

As migrações e o seed idempotente são executados automaticamente. A conexão padrão é `Server=(localdb)\mssqllocaldb;Database=CineCatalogDb;...`; em sistemas sem LocalDB, defina `ConnectionStrings__DefaultConnection` para uma instância SQL Server acessível.

## Configuração

| Chave | Finalidade |
|---|---|
| `ConnectionStrings:DefaultConnection` | Conexão do SQL Server |
| `Jwt:Key` | Segredo HMAC com pelo menos 32 bytes; obrigatório e não deve ser versionado |
| `Jwt:Issuer` / `Jwt:Audience` | Emissor e audiência aceitos |
| `Jwt:DurationInMinutes` | Duração do access token; padrão `15` |
| `Jwt:RefreshTokenDurationInDays` | Validade renovável de 30 dias a partir do login ou da última renovação. Sair ou trocar a senha encerra a sessão. |
| `Tmdb:ApiKey` | API key v3 ou token de leitura v4 do serviço externo |
| `Tmdb:BaseUrl` / `Tmdb:ImageBaseUrl` | Endpoints do provedor e das imagens |
| `Tmdb:WatchRegion` | Região de streaming; padrão `BR` |
| `Tmdb:Resilience:TimeoutSeconds` | Timeout de cada chamada externa |
| `Tmdb:Resilience:FailureRatio` | Proporção que abre o circuito |
| `Tmdb:Resilience:SamplingDurationSeconds` | Janela de amostragem do circuit breaker |
| `Tmdb:Resilience:MinimumThroughput` | Volume mínimo antes de avaliar a proporção |
| `Tmdb:Resilience:BreakDurationSeconds` | Tempo de abertura do circuito |
| `FrontendUrl` | Única origem permitida pela política CORS; padrão `http://localhost:52011` |

Use User Secrets em desenvolvimento e variáveis de ambiente/secret store em ambientes publicados. Em variáveis de ambiente, substitua `:` por `__`, por exemplo `Jwt__Key` e `Tmdb__ApiKey`.

## Docker

Por padrão o Compose inicia SQL Server 2022 e a API. O perfil `web` inclui a interface React no Nginx. Mantenha os dois repositórios em pastas irmãs e execute os comandos na raiz da API.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
# Edite .env e substitua os três valores de exemplo.
docker compose -p cinecatalog --profile web up -d --build
docker compose -p cinecatalog --profile web ps
```

A API atende em `http://localhost:8080/api/Movies` e o SQL Server fica na rede interna. O Compose aguarda a verificação de saúde do banco antes de iniciar a API em Production.

Abra [a interface](http://localhost:8088) e confira [os filmes pelo proxy](http://localhost:8088/api/Movies). No Docker Desktop, os serviços aparecem no grupo **cinecatalog**. Para pausar sem apagar o volume, use `docker compose -p cinecatalog --profile web stop`. O banco do Docker é independente do LocalDB. Preserve as credenciais do volume e não versione o arquivo de ambiente. Em implantação pública, configure HTTPS e informe o canal de contato em `VITE_PRIVACY_EMAIL` no build da interface.

## Testes e CI

O teste ArchUnitNET verifica as dependências do domínio e da aplicação. Para incluir os testes isolados de SQL Server e Redis, inicie o Docker e defina `CINECATALOG_CONTAINERS=1` antes de executar `dotnet test`. Eles usam Testcontainers, não o banco do Compose.

```powershell
dotnet test "CineCatalog.Tests/CineCatalog.Tests.csproj"
```

A suíte contém testes dos agregados e casos de uso, regras de arquitetura, round-trip relacional em SQLite, concorrência otimista, segurança dos controllers, integração de autenticação e do adaptador TMDb, incluindo `snake_case`, fallback, circuit breaker e timeout.

O workflow `.github/workflows/ci.yml` restaura, compila com warnings como erros, executa testes com cobertura, publica a API e valida a construção da imagem Docker.

## Estrutura de pastas

```text
CineCatalog-API/
├── CineCatalog API/                  # Host e adaptadores HTTP
│   ├── Contracts/                    # Corpos HTTP por operação
│   ├── Controllers/                  # Rotas e adaptação de entrada e saída
│   ├── Extensions/                   # Swagger
│   ├── Middlewares/                  # Tradução global de exceções
│   ├── Program.cs                    # Composition root e pipeline
│   ├── appsettings*.json
│   └── Dockerfile
├── src/
│   ├── CineCatalog.Domain/
│   │   ├── Entities/                 # Movie, User, Genre, Review e Favorite
│   │   ├── ValueObjects/             # Email, nota, metadados e streaming
│   │   └── Exceptions/
│   ├── CineCatalog.Application/
│   │   ├── Interfaces/               # Portas de entrada
│   │   ├── Ports/                    # Portas por recurso e modelos de leitura
│   │   ├── Services/                 # Casos de uso
│   │   ├── DTOs/                     # Contratos de entrada e saída
│   │   ├── Validators/
│   │   └── Mappings/
│   └── CineCatalog.Infrastructure/
│       ├── Data/                     # DbContext, configurações, codec e seed
│       ├── Migrations/
│       ├── Repositories/             # Adaptadores EF Core
│       ├── Security/                 # BCrypt, JWT e digest
│       └── ExternalServices/Tmdb/    # Adaptador do catálogo externo
├── CineCatalog.Tests/
├── docker-compose.yml
├── API_STRUCTURE.md
└── CineCatalog API.slnx
```

## Projetos relacionados

- [CineCatalog Web](https://github.com/Gabriel-Oliveira-Prado/CineCatalog.Web)

## Licença

Distribuído sob a [licença MIT](LICENSE). O uso da API do TMDb continua sujeito aos termos do próprio TMDb.

### Cadastro de telas e acesso por conta

A migração `RegisterAppScreens` cria `AppScreens` (chave estável, rota, título e necessidade de login) e `UserScreenRules` (exceções por conta e tela). Sem exceção, o visitante vê as telas públicas; uma conta também recebe as telas autenticadas. Nas telas privadas, `Allowed` controla acesso e `Visible` controla o atalho na navegação. Ocultar um atalho não bloqueia o endereço. As páginas públicas continuam públicas, mesmo que um atalho seja ocultado.

`GET /api/screens` retorna as decisões efetivas apenas para a sessão atual. Não há endpoint público para conceder privilégios. Exceções são administradas no banco usando o ID da conta e a chave da tela. Os controladores de dados privados verificam acesso independentemente dos menus. Logout e exclusão de conta continuam disponíveis no servidor.

Consulta somente leitura no SQL Server para conferir as telas de uma conta (informe o identificador no parâmetro `@UserId`):

```sql
SELECT s.[Key], s.[Path],
       CONVERT(bit, p.Acesso) AS Acesso,
       CONVERT(bit, CASE WHEN p.Acesso = 0 THEN 0 ELSE COALESCE(r.Visible, 1) END) AS Visivel
FROM Users AS u
CROSS JOIN AppScreens AS s
LEFT JOIN UserScreenRules AS r ON r.UserId = u.Id AND r.ScreenKey = s.[Key]
CROSS APPLY (VALUES (CASE
    WHEN s.[Key] = 'admin' AND (u.AccessLevel NOT IN (2,3,4) OR u.IsActive = 0) THEN 0
    WHEN s.RequiresAccount = 0 THEN 1
    ELSE COALESCE(r.Allowed, 1) END)) AS p(Acesso)
WHERE u.Id = @UserId
ORDER BY s.[Path];
```

### Descoberta e estatísticas

- `GET /api/movies/suggestions?q=...` combina até seis sugestões locais e externas sem importar filmes na digitação. `GET /api/movies/external/{externalId}` resolve o ID local ao abrir a ficha.
- `GET /api/movies/{id}/collection` exibe a coleção cadastrada no TMDB em ordem de lançamento. Filmes sem data aparecem no final. Retorna 204 quando não há coleção com mais de um título.
- `GET /api/movies/recommendations` requer autenticação. Calcula afinidade por gênero no acervo local, somando três pontos por favorito e a diferença entre cada nota e três. Exclui títulos já avaliados ou favoritados e devolve até 12 filmes, sem cache compartilhado.
- O filtro de streaming usa a região configurada (BR por padrão). Ele complementa o acervo com até 20 referências populares da plataforma ou consulta as ofertas dos títulos da pesquisa. Não é uma listagem exaustiva do catálogo do serviço.
- Os perfis retornam `recentComments` (até quatro avaliações com comentário) e `stats`, sem aplicar o filtro de notas. A estimativa de tempo soma a duração conhecida dos filmes avaliados uma vez por título; não há medição de reprodução. Os gêneros consideram notas públicas de B, A ou S.

### Personalização do perfil público

`PUT /api/profiles/me/appearance` altera somente a bio e a foto da sessão autenticada. A bio aceita até 160 caracteres. Para trocar a foto, o cliente envia apenas um recorte RGB de 192 × 192 pixels, codificado em Base64 no campo `photoRgb`. A API gera um PNG sem os metadados do arquivo original. Omitir a foto conserva a atual; `removePhoto: true` a remove. O catálogo transporta apenas o endereço da foto, nunca os pixels em cada avaliação.

### Análise de comportamento local

Com consentimento explícito em **Preferências de cookies**, a home e o catálogo sem pesquisa enviam cliques e faixas de rolagem de visitantes. Cada entrada na página gera um novo código aleatório. Não se capturam DOM, imagem da tela, textos, URL, nome, conta nem IP na tabela. O replay é esquemático: grade 10×10, tipo de interação, ordem e segundos relativos. A coleta respeita DNT/GPC; desligá-la interrompe novos envios. A limpeza horária remove registros com mais de sete dias. O limite é 80 eventos por visita no cliente e há limitação de requisições no servidor.

Para abrir o painel, execute `./tools/Export-BehaviorReport.ps1` no PowerShell e abra o HTML local indicado. A exportação consulta no máximo 15 mil eventos recentes e não cria endpoint público de consulta. Fora do LocalDB, forneça a conexão de leitura via variável `CINECATALOG_REPORT_CONNECTION`. Não publique o relatório gerado: snapshots exportados não são apagados pela retenção do banco.
