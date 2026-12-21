# CSharpBase

Modelo de API com .NET 11, PostgreSQL, EF Core e JWT local. A solução contém quatro projetos. A única entidade inicial é User.

| Projeto | Responsabilidade |
|---|---|
| Api | Controllers, DTOs, FluentValidation, JWT, middlewares e documentação OpenAPI |
| Domain | Entidades, serviços, contratos de repositório e transações |
| IoC | Registro dos serviços, persistência e configuração da conexão |
| Repository | DbContext, mapeamentos, migrations e operações no PostgreSQL |

O domínio não depende da API nem do Entity Framework. A API chama os serviços por interfaces. IoC liga os contratos às implementações em cada requisição.

## Criar outra solução

Na raiz do repositório original, instale o template local uma vez. Gere a nova solução fora da pasta original.

```powershell
dotnet new install .
Set-Location ..
dotnet new csharp-base -n MinhaApi
Set-Location MinhaApi
```

O template cria a solução, substitui o nome no Swagger, no Dockerfile e nas configurações do JWT, e gera um identificador de segredos próprio. Os projetos mantêm os nomes Api, Domain, Repository e IoC. O diretório gerado não inclui o instalador do template nem configurações locais.

## Primeira execução local

Use o SDK .NET 11, PowerShell 7.1 ou superior e um PostgreSQL acessível. Também é possível usar o ambiente Docker da próxima seção. Execute os comandos na raiz da solução desejada.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
./scripts/setup.ps1
./scripts/update-database.ps1
dotnet run --project Api -- --urls http://localhost:5050
```

O setup restaura a ferramenta local dotnet-ef, gera Local.Secrets.props exclusivo da cópia e solicita a conexão apenas se estiver ausente. Gera uma chave JWT aleatória quando necessário. A conexão pode seguir o formato `Host=localhost;Port=5432;Database=app;Username=usuario;Password=senha`. Confira o banco antes de confirmar a aplicação das migrations. Para criar uma nova migration use `./scripts/create-migration.ps1 -Name MinhaAlteracao`.

O identificador local substitui o identificador padrão vinculado ao caminho da solução. Ao migrar de uma versão anterior da base, os segredos antigos permanecem no armazenamento anterior. Configure os dados novamente na primeira execução. Preserve Local.Secrets.props na sua máquina e nunca o versione.

Nas próximas execuções, defina as duas variáveis de ambiente e use o último comando. Use User Secrets apenas para desenvolvimento. Para outros ambientes, forneça ConnectionStrings__Default, Jwt__Key (pelo menos 32 bytes aleatórios em Base64), Jwt__Issuer e Jwt__Audience por configuração externa. Aplique as migrations explicitamente. Configure HTTPS antes de expor a aplicação.

## Ambiente Docker opcional

```powershell
./scripts/setup.ps1 -Docker
docker compose up -d --build
docker compose down
```

O setup cria um .env local e recusa sobrescrita. O Compose inicia o PostgreSQL 17 em uma rede interna ao projeto, aplica o pacote de migrations via serviço migrate e inicia a API em Development em http://localhost:5050. A porta do PostgreSQL não é publicada. O volume pgdata persiste após o comando down. Guarde o .env enquanto reutilizar o volume. O banco deste ambiente usa credenciais próprias de desenvolvimento. O Dockerfile publica a API como usuário sem privilégios.

## Endpoints

| Método e rota | Acesso | Resultado |
|---|---|---|
| POST /auth/login | Público | JWT e validade em UTC ou 401 |
| GET /health/live | Público | 200 quando o processo responde |
| GET /health e /health/ready | Público | 200 com conexão disponível, 503 se o banco estiver indisponível |
| GET /swagger | Development | Interface de teste |

A base não cria usuários automaticamente. Quando seu projeto tiver um usuário cadastrado, use as credenciais dele no [Swagger](http://localhost:5050/swagger). Cole apenas o accessToken em **Authorize**. O login não retorna a entidade. PasswordHash é ignorado na serialização. A exclusão lógica impede novos logins. Tokens já emitidos podem ser aceitos até o vencimento.

## Verificação e CI

```powershell
./scripts/verify.ps1
```

O script restaura ferramentas e pacotes, compila em Release, verifica formatação e alterações de modelo sem migration e executa checks/Smoke.cs. Os testes usam SQLite em memória e um servidor HTTP temporário em localhost. Não exigem JWT ou conexão locais. As versões dos projetos estão centralizadas em Directory.Packages.props e as regras de compilação e auditoria em Directory.Build.props. O global.json seleciona o SDK estável da série 11.0.

Para incluir PostgreSQL, configure TEST_POSTGRES apontando exclusivamente para um banco descartável chamado csharp_base_ci em localhost ou 127.0.0.1 e execute `./scripts/verify.ps1 -Postgres`. O teste aplica migrations nesse banco, verifica concorrência e exclusão lógica e remove seu registro de teste. Os dois arquivos de verificação rodam diretamente pelo SDK, sem projeto adicional na solução.

O workflow .github/workflows/ci.yml roda em push e pull request. Usa um serviço PostgreSQL descartável, valida o Compose e compila a imagem. Não publica imagens e não faz deploy. Para uma checagem isolada, use `dotnet run --file checks/Smoke.cs`.

## Estender a base

1. Crie a entidade e o contrato em Domain. Implemente o serviço em Domain/Services.
2. Crie o mapeamento em Repository/Configurations herdando de BaseEntityConfiguration. O contexto registra as configurações automaticamente. Para operações simples injete `IRepository<Entidade, Guid>`. Para consultas específicas estenda BaseRepository como em UserRepository. FindAsync retorna uma entidade rastreada. Altere seus campos e chame SaveChangesAsync para persistir.
3. Registre os serviços em IoC/ServiceInitializer.cs e os repositórios em IoC/RepositoryInitializer.cs. Controllers exigem JWT por padrão. Use [AllowAnonymous] apenas para rotas públicas.
4. Gere e revise a migration antes de aplicá-la.

```powershell
dotnet ef migrations add NomeDaAlteracao --project Repository --startup-project Api
dotnet ef database update --project Repository --startup-project Api
```

## Usar o repositório

As entidades ficam em `Domain/Data/Entities` e herdam de `BaseEntity`, definida em `_Base/BaseEntity.cs`. A classe reúne Id (Guid), CreatedBy, UpdatedBy, CreatedAt, UpdatedAt e DeletedAt. O repositório genérico aceita também outras chaves via `IEntity<TKey>`. O exemplo abaixo usa `IUserRepository users` e um `CancellationToken ct`.

```csharp
var page = await users.GetPagedAsync(
    page: 1, pageSize: 20,
    select: u => new { u.Id, u.UserName },
    filter: u => u.UserName.StartsWith("A"),
    orderBy: q => q.OrderByDescending(u => u.CreatedAt),
    ct: ct);

var total = await users.CountAsync(ct: ct);
var lastChange = await users.MaxAsync(u => (DateTimeOffset?)u.UpdatedAt, ct: ct);
var removed = users.QueryDeleted(u => u.UpdatedBy == "admin");
```

- `GetAsync`, `GetByIdsAsync`, `GetAllAsync` e `Query` leem sem rastrear. `FindAsync` rastreia para edição. `Query` e `QueryDeleted` permitem compor LINQ antes de executar a consulta dentro do escopo atual.
- `GetPagedAsync` retorna Rows, RowCount, Page e PageCount, com páginas a partir de 1. Omita select para retornar entidades. A ordenação usa Id para desempatar. Projete apenas campos públicos nas respostas da API, omitindo PasswordHash.
- `CountAsync`, `ExistsAsync`, `MinAsync` e `MaxAsync` consideram apenas ativos. Para mínimo ou máximo sobre um conjunto vazio, use um seletor anulável.
- `InsertAsync`, `UpdateAsync`, `UpdatePartialAsync(id, entidade => ..., actorId, ct)` e `DeleteAsync` salvam imediatamente. Na atualização completa envie todos os campos escalares editáveis. Para agrupar mudanças, use Add, FindAsync ou Remove e finalize com `SaveChangesAsync(ct, actorId)`. O salvamento explícito abrange todas as alterações pendentes do contexto. As gravações imediatas rejeitam mudanças pendentes de outras entidades.
- `InsertRangeAsync` e `UpdateRangeAsync` recebem entidades. `DeleteRangeAsync` e `HardDeleteRangeAsync` recebem IDs. Cada lote retorna as entidades afetadas e usa um único SaveChanges. Atualizações em lote exigem IDs únicos. IDs ausentes são ignorados em lote. Alterações individuais de registros ausentes lançam KeyNotFoundException.
- Remove e DeleteAsync fazem exclusão lógica. O login ignora usuários excluídos e o nome continua reservado. HardDeleteAsync e HardDeleteRangeAsync apagam definitivamente, inclusive itens já excluídos logicamente.
- A auditoria usa primeiro o actorId explícito, depois o identificador do JWT e, por último, `system`. Nunca aceite actorId diretamente de um formulário. O contexto grava datas em UTC, preserva a criação e registra o responsável pela exclusão em UpdatedBy. A migration AddEntityAudit atribui a registros anteriores a data de aplicação e o marcador `migration`, pois não há histórico anterior.

### Concorrência e operações diretas

No PostgreSQL, Version é mapeada para xmin. Preserve a versão recebida na leitura ao montar um objeto desconectado para UpdateAsync ou UpdateRangeAsync. Conflitos de versão geram HTTP 409. A migration de concorrência registra a mudança no modelo sem criar uma coluna de sistema. Operações parciais por ID carregam a versão atual no servidor.

Para grandes volumes use um escopo sem entidades desse tipo rastreadas. As operações abaixo executam SQL diretamente e retornam a contagem afetada. Não dependem de SaveChanges. O filtro deve incluir a versão esperada quando for necessário controle de concorrência.

- ExecuteUpdateAsync recebe filtro, seletor de campo escalar e valor, preservando chaves e auditoria.
- ExecuteSoftDeleteAsync marca os ativos como excluídos e atualiza o responsável e a data.
- ExecuteDeleteAsync remove fisicamente todos os registros correspondentes, inclusive os já excluídos logicamente.

## Serviços e pesquisa

Use `BaseService<TEntity, TRepository>` para entidades com Guid. Cada serviço pode expor só o contrato necessário, como IUserService, ou estender IBaseService se todas as operações forem adequadas. O serviço base oferece leitura, gravação individual e em lote, atualização parcial e exclusão lógica. Exclusão física exige acesso explícito ao repositório.

`BaseSearchParameter` começa na página 1 com 20 registros. Aceita de 1 a 100 registros por página. OrderBy aceita Id, CreatedAt, CreatedBy, UpdatedAt e UpdatedBy. Use IsDesc para inverter a ordem. Sobrescreva Order no serviço para acrescentar campos permitidos. Exemplo dentro de um serviço de usuários com acesso à base genérica:

```csharp
var search = new BaseSearchParameter { Page = 1, PageSize = 10, OrderBy = "CreatedAt", IsDesc = true };
var result = await GetPagedAsync(search, select: u => new { u.Id, u.UserName }, ct: ct);
```

## Transações

Injete `IUnitOfWork` e os repositórios no mesmo escopo. Inicie a transação antes das alterações. O exemplo supõe duas entidades já preparadas pelo serviço.

```csharp
await using var tx = await unitOfWork.BeginTransactionAsync(ct);
await repository.InsertAsync(first, ct: ct);
repository.Add(second);
await tx.CommitAsync(ct);
```

CommitAsync grava as alterações pendentes e confirma a transação. RollbackAsync ou o descarte sem commit desfaz as gravações e limpa o rastreamento do contexto inteiro. Recarregue as entidades após rollback. Para uma única gravação simples, basta SaveChangesAsync.

## Controllers, validação e erros

- Herde de BaseController para acessar CurrentUser e CorrelationId. ICurrentUser lê o identificador da claim sub, o nome de name e os papéis de role. O emissor local inclui sub e name. Não há cadastro de papéis.
- Separe requisições e respostas em Api/DTO. Use PublicBaseDto para expor Id e PrivateBaseDto quando a auditoria puder ser exibida. A escolha do DTO não substitui autorização.
- Crie um BaseValidator<T> especializado em Api/Validators. Registre IValidator<T> em ServiceCollectionExtensions e invoque ValidateAsync com o token de cancelamento, como em AuthController. As regras invariantes do domínio continuam nos serviços.
- ApiExceptionHandler devolve Problem Details para validação (400), credenciais inválidas (401), acesso negado (403), registro ausente (404), conflito (409), regra de negócio (422) ou falha interna (500). Use mensagens públicas nas exceções de domínio. Erros inesperados e falhas de persistência retornam uma mensagem genérica.
- O middleware registra em JSON método, modelo da rota, status, duração e identificador do usuário. A correlação acompanha o escopo do log. O registro de requisições não coleta corpo, senha, token ou query string.

## Configuração HTTP

| Chave | Padrão | Uso |
|---|---|---|
| Jwt:LifetimeMinutes | 30 | Duração dos tokens em minutos |
| Cors:AllowedOrigins | [] | Sem origens externas liberadas. Use uma lista como `["https://app.exemplo.com"]`, sem barra final |
| RateLimit:GlobalPermitLimit | 120 | Requisições por IP por janela, incluindo o login |
| RateLimit:LoginPermitLimit | 10 | Limite adicional por IP no login |
| RateLimit:WindowSeconds | 60 | Janela fixa em segundos. Ao exceder, a API responde 429 |
| CorrelationId:HeaderName | X-Correlation-ID | Cabeçalho de correlação |
| Compression:EnableForHttps | false | Brotli e Gzip em HTTP. Avalie respostas com segredos ou conteúdo refletido antes de ativar em HTTPS |

Os contadores são locais a cada instância e usam o IP observado pelo servidor. Atrás de proxy, configure encaminhamento apenas para proxies confiáveis. Reinicie a API após mudar as opções. A configuração de JWT é validada ao iniciar o servidor.

## Conexão e proxy

Postgres:Timeout e Postgres:CommandTimeout usam segundos. Postgres:MaxPoolSize limita o pool. Valores explícitos da conexão têm prioridade. Postgres:OpenRetries aceita de 0 a 4 tentativas adicionais de abertura assíncrona diante de falhas transitórias. Comandos SQL e transações não são repetidos.

Proxy:TrustedProxies começa vazio. Para um proxy reverso confiável, informe os IPs exatos em uma lista. A aplicação processa um salto de X-Forwarded-For e X-Forwarded-Proto. O endereço resultante é usado nos limites por IP. O proxy deve controlar esses cabeçalhos.

Erros HTTP trazem code e correlationId. Para falhas internas, o log registra tipo, causa, pilha e contexto sem incluir mensagens arbitrárias da exceção no log personalizado. Não habilite dados sensíveis do EF em produção.
