# Execução local

Como rodar o boilerplate na sua máquina: pré-requisitos, caminho principal do clone à tela autenticada, caminhos alternativos e problemas frequentes. Os comandos são PowerShell: o Windows PowerShell 5.1 serve, e o PowerShell 7 roda também em Linux e macOS.

- [Pré-requisitos](#pré-requisitos)
- [Caminho principal](#caminho-principal)
- [Caminhos alternativos](#caminhos-alternativos)
  - [Stack de exploração](#stack-de-exploração)
  - [Duas instalações (A e B)](#duas-instalações-a-e-b)
  - [API fora de containers](#api-fora-de-containers)
  - [Desenvolvimento do frontend](#desenvolvimento-do-frontend)
  - [Testes do backend](#testes-do-backend)
  - [E2E](#e2e)
- [Problemas frequentes](#problemas-frequentes)

## Pré-requisitos

- **Git.**
- **Docker** com Compose v2 (Docker Desktop ou Engine Linux). Os testes de integração sobem PostgreSQL real descartável via Testcontainers.
- **Shell:** Windows PowerShell 5.1 ou PowerShell 7. O caminho principal foi validado no 5.1 nas L1–L4 e no 7 na L5; o PowerShell 7 também roda em Linux e macOS. O roteiro dos E2E ([preparar-acesso-local.ps1](../infra/scripts/preparar-acesso-local.ps1)) exige o PowerShell 7 (`pwsh`) na versão indicada no cabeçalho do próprio script.
- **.NET SDK** da feature band declarada em [global.json](../global.json), **somente** para desenvolver o backend e rodar seus testes.
- **Node.js** na versão de [frontend/.nvmrc](../frontend/.nvmrc), **somente** para desenvolver o frontend e rodar seus testes; executar a aplicação não exige Node (a interface é compilada dentro da imagem da API).

## Caminho principal

Do clone limpo à tela autenticada, só com a instalação A. São 10 passos para colar em sequência, **na mesma janela** do PowerShell, sem editar arquivo à mão. Não é preciso .NET nem Node: a API e a interface são compiladas dentro das imagens.

**Antes de começar**: Git, PowerShell e Docker instalados, com o Docker rodando (`docker info` responde sem erro) e a porta 8080 livre.

**Duas credenciais diferentes** aparecem no caminho; não as confunda:

| Credencial | Para que serve | De onde vem |
| :--- | :--- | :--- |
| Logins e senhas de infraestrutura (`LOGIN_OPERADOR_ACESSO`, `SENHA_*`) | Só para os containers e os comandos administrativos (`conta criar`, `acesso revisar`). **Nunca** para entrar na tela | Gerados no passo 3 e guardados em `infra/.env.local`; você não precisa conhecê-los |
| Conta da interface (`acesso@example.invalid` e a senha que você escolher) | Entrar no navegador | Criada por você no passo 6 |

### 1. Clonar

Em uma pasta nova (troque a URL pela do repositório):

```powershell
git clone <url-do-repositório> boilerplate
Set-Location ./boilerplate
```

Esperado: a pasta `boilerplate` criada e o terminal dentro dela.

### 2. Variáveis desta sessão

Os ids são os de `infra/.env.example`. Se fechar a janela, cole este bloco de novo:

```powershell
$compose = './infra/compose.yaml'
$localA = './infra/.env.local'
$tenantA = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
$ambienteA = '11111111-1111-4111-8111-111111111111'
$origemA = 'http://localhost:8080'
```

Esperado: nenhuma saída.

### 3. Criar o arquivo privado `infra/.env.local`

O arquivo nasce do exemplo, com senhas de infraestrutura aleatórias: nada é exibido e o Git o ignora. A instalação começa **inativa**, como a migration exige. Se o arquivo já existir, o bloco para sem alterá-lo:

```powershell
if (Test-Path $localA) { throw "$localA já existe. Apague-o só se for descartável ou siga com ele." }
function New-SegredoLocal {
    $alfabeto = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $alfabeto[$_ % $alfabeto.Length] })
}
$valores = @{
    EstadoTenant                = 'Inativo'
    SENHA_SUPERUSUARIO_POSTGRES = New-SegredoLocal
    SENHA_OWNER                 = New-SegredoLocal
    SENHA_RUNTIME               = New-SegredoLocal
    LOGIN_OPERADOR_ACESSO       = 'appdb_cliente_a_op_local'
    SENHA_OPERADOR_ACESSO       = New-SegredoLocal
    LOGIN_AGENDADOR             = 'appdb_cliente_a_agendador_1'
    SENHA_AGENDADOR             = New-SegredoLocal
}
$exemplo = [System.IO.File]::ReadAllLines((Resolve-Path './infra/.env.example').Path, [System.Text.Encoding]::UTF8)
[string[]] $linhas = $exemplo | ForEach-Object {
    $chave = ($_ -split '=', 2)[0]
    if ($_ -notmatch '^\s*#' -and $valores.ContainsKey($chave)) { "$chave=$($valores[$chave])" } else { $_ }
}
[System.IO.File]::WriteAllLines((Join-Path (Get-Location).Path $localA), $linhas, (New-Object System.Text.UTF8Encoding $false))
docker compose --project-name boilerplate-a -f $compose --env-file $localA config --quiet
```

Esperado: nenhuma saída (o `config --quiet` só fala se houver erro; uma variável obrigatória sem valor aparece como `required variable ... is missing a value`).

### 4. Construir as imagens e criar o banco do zero

O `down --volumes` apaga uma instalação A local anterior (projeto `boilerplate-a`), inclusive o banco: só faça isso com dados descartáveis. O build leva alguns minutos na primeira vez:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA down --volumes
docker compose --project-name boilerplate-a -f $compose --env-file $localA build api migrations operations
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d --wait postgres
```

Esperado: o último comando termina com o serviço `postgres` saudável (`Healthy`).

### 5. Aplicar a migration inicial

A inicialização de banco vazio é autorizada só nesta execução, pelo `-e`:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile migrations run --rm -e Migracoes__PermitirInicializarBancoVazio=true migrations dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext -- --tenant-id $tenantA --environment-id $ambienteA
```

Esperado: termina com `Applying migration '…_EsquemaInicialAcessoTenant'.` e `Done.`. Uma linha `Failed executing DbCommand … __EFMigrationsHistory` antes disso é **normal** num banco vazio: o EF Core procura o histórico, não encontra e o cria. A API não executa migrations ao iniciar.

### 6. Criar a conta da interface

Escolha a senha **antes**: 12 a 128 caracteres, com maiúscula, minúscula, dígito e símbolo (por exemplo, no formato `Exemplo-Sc001-2026`), **sem acentos nem `~ ^ ´ ¨ "`** (teclas de composição podem gerar caracteres diferentes no terminal do container). O comando pede `Senha:` e `Confirmação da senha:` **sem mostrar o que é digitado**: escreva a senha num editor de texto, copie e cole nos dois pedidos, e use a mesma cópia no navegador.

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations conta criar --id-tenant $tenantA --id-ambiente $ambienteA --email acesso@example.invalid --nome-exibicao "Teste A" --perfil administrador
```

Esperado: um JSON com `"resultado":"sucesso"` e um `idUsuario`. As linhas `Cannot load library libgssapi_krb5.so.2` são **inofensivas** (o driver do PostgreSQL procura Kerberos, não acha e segue com usuário e senha). A senha escolhida é **provisória** e vale 7 dias: no primeiro acesso a tela pede uma senha nova (passo 9).

### 7. Conferir a conta

Cole o `idUsuario` do JSON quando o PowerShell pedir (ele só é usado em "Problemas frequentes", se for preciso redefinir a senha):

```powershell
$idUsuarioA = Read-Host 'Cole o idUsuario do JSON acima'
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations acesso revisar --id-tenant $tenantA --id-ambiente $ambienteA
```

Esperado: JSON com `"resultado":"sucesso"` e a conta com `"perfil":"administrador"` e `"senhaProvisoria":"pendente"`. As permissões vêm do perfil da conta.

### 8. Ativar a instalação e subir a API

```powershell
$caminhoA = (Resolve-Path $localA).Path
$texto = [System.IO.File]::ReadAllText($caminhoA) -replace '(?m)^EstadoTenant=Inativo', 'EstadoTenant=Ativo'
[System.IO.File]::WriteAllText($caminhoA, $texto, (New-Object System.Text.UTF8Encoding $false))
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d api
foreach ($tentativa in 1..30) { try { Invoke-RestMethod "$origemA/health/ready"; break } catch { Start-Sleep -Seconds 2 } }
(Invoke-WebRequest "$origemA/health/live" -UseBasicParsing).StatusCode
Invoke-RestMethod "$origemA/api/v1/tenant"
(Invoke-RestMethod "$origemA/openapi/v1.json").openapi
```

Esperado, na ordem: `status` = `ready` (a API leva alguns segundos para subir; `/health/ready` confere as opções, o marcador e a versão do banco); `200` (processo vivo, sem banco); o id e o nome da empresa (`Cliente A (Exemplo Local)`) e o `buildId`, sem precisar de `X-Tenant-Id`; e o texto da versão do OpenAPI do contrato publicado.

### 9. Entrar no navegador e trocar a senha provisória

Abra `http://localhost:8080/` em Chrome, Edge ou Firefox atualizado (no Windows, `Start-Process "$origemA/"` abre o navegador padrão).

A entrada mostra **Cliente A (Exemplo Local)**. Entre com **`acesso@example.invalid`** e a senha do passo 6, não com o login de infraestrutura. A tela "Troque sua senha" pede a senha atual (a do passo 6) e uma nova, na mesma política; guarde a nova, é ela que vale daqui em diante.

Esperado depois da troca: a tela "Meu acesso" com a conta (Teste A), a empresa, "Sessão válida até HH:MM, ou após 30 min sem uso" (com a data quando a validade cai em outro dia) e as permissões do perfil Administrador, entre elas "Consultar o próprio contexto de acesso — `foundation.context.read`"; no menu, "Meu acesso" e "Contas". **Sair** volta à entrada. Se a senha não for aceita, veja [Problemas frequentes](#problemas-frequentes).

### 10. Encerrar

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA down
```

Esperado: os containers `api` e `postgres` removidos. Para apagar também o banco, acrescente `--volumes` (só com dados descartáveis); o próximo caminho principal recomeça do passo 4.

## Caminhos alternativos

Cada caminho diz quando usá-lo e o que pressupõe. Salvo onde indicado, pressupõem o [caminho principal](#caminho-principal) feito ao menos uma vez (a instalação A existe, com `infra/.env.local`).

### Stack de exploração

**Quando usar:** ver a interface funcionando à mão, com dados sintéticos. **Pressupõe:** Docker e o PowerShell 7 (`pwsh`); não depende do caminho principal, porque usa um projeto Compose próprio (`boilerplate-e2e`, porta 8090).

A mesma stack do E2E serve para ver o sistema à mão, com dados sintéticos e sem tocar nas instalações A e B.

1. **Subir:** com o Docker Desktop iniciado, na raiz do repositório, `pwsh ./infra/scripts/preparar-acesso-local.ps1` (cerca de 2 min). A interface fica em `http://localhost:8090`; use um perfil de navegador separado do da instalação A (cookies não são isolados por porta). Os contêineres voltam sozinhos quando o Docker Desktop reinicia.
2. **Senhas:** ficam em `infra/.env.e2e.playwright.local` (privado, ignorado pelo Git; nunca copiar para outro lugar). Para cada conta, `E2E_EMAIL_<CHAVE>`, `E2E_PROVISORIA_<CHAVE>` e `E2E_SENHA_<CHAVE>`, com `<CHAVE>` = `ADM` (administrador do cliente), `SUP` (suporte, `administrador` protegida), `A`, `B`, `C`, `TEMA` (`usuario`) e `SEM` (sem permissão nenhuma). Logo depois do preparo vale a **provisória**: ao entrar, a interface pede a troca (a nova senha é a que você escolher). Depois de `npx playwright test`, vale a **definitiva** (`E2E_SENHA_*`), porque o projeto `primeiro-acesso` fez a troca.
3. **Roteiro curto (L5):** entre com `ADM` → **Contas** (busca ao digitar e filtros) → **Nova conta** (anote a senha provisória) → numa janela anônima, entre com a conta nova e troque a provisória → de volta como `ADM`, **Ações** na linha da conta (bloquear, redefinir senha, trocar perfil, desativar…) → **Minha conta** (nome, senha) e o seletor de tema. Estreite a janela para ver as três faixas da navegação e o diálogo em tela cheia.
4. **Senha esquecida:** `pwsh ./infra/scripts/preparar-acesso-local.ps1 -NovaSenhaProvisoria pessoa.c@example.invalid` gera uma provisória nova para a conta e a grava no mesmo arquivo.
5. **Encerrar:** `pwsh ./infra/scripts/preparar-acesso-local.ps1 -Encerrar` remove volumes e arquivos privados (o próximo preparo gera senhas novas).

### Duas instalações (A e B)

**Quando usar:** conferir o isolamento entre duas empresas (cada uma com a própria API e o próprio banco). **Pressupõe:** o caminho principal feito para a instalação A; a B repete o mesmo roteiro com outro arquivo privado e valores distintos. Na primeira vez, comece pelo [caminho principal](#caminho-principal).

Cada instalação é um **projeto Compose** (`--project-name`) com um **env privado** próprio. Volumes e redes são nomeados por projeto; não há `container_name` global.

Variáveis privadas (`.env.local`). Se o caminho principal já criou o arquivo da A, pule a primeira linha, porque o `Copy-Item` sobrescreve:

```powershell
Copy-Item infra/.env.example infra/.env.local     # instalação A (projeto boilerplate-a)
Copy-Item infra/.env.example infra/.env.b.local   # instalação B (projeto boilerplate-b)
```

Preencha os valores marcados como “definir valor privado”. Arquivos `infra/.env*.local` são ignorados pelo Git e nunca devem ser versionados. O exemplo sozinho **não sobe nada**: variáveis obrigatórias vazias fazem o Compose falhar (`${VAR:?}`).

A tabela de variáveis e o uso de cada credencial estão na [referência técnica](referencia-tecnica.md#variáveis-da-instalação).

Para validar A e B juntas, use `--project-name boilerplate-b`, `--env-file infra/.env.b.local` e valores distintos de `IdTenant`, `IdAmbiente`, `BANCO_APP`, `PORTA_API` e segredos. Portas diferentes no mesmo hostname **não** isolam cookies: use cookie jars separados.

### API fora de containers

**Quando usar:** depurar a API no host (F5 ou `dotnet run`). **Pressupõe:** o .NET SDK da feature band de [global.json](../global.json) e o PostgreSQL da instalação A criado e migrado (passos 1 a 5 do caminho principal).

Os comandos usam a variável `$compose` (`infra/compose.yaml`), definida no caminho principal.

Para depurar a API fora do container, publique o PostgreSQL **somente no loopback** com o override de depuração (defina `PORTA_POSTGRES_DEPURACAO` no env privado):

```powershell
docker compose --project-name boilerplate-a -f $compose -f infra/compose.depuracao.yaml --env-file infra/.env.local up -d postgres
```

O perfil [launchSettings.json](../backend/src/App.Api/Properties/launchSettings.json) traz só valores não secretos (identidade da instalação A, Development e key ring em `keyrings/cliente-a`, ignorado pelo Git). A string de conexão **não** é versionada: informe a da role `<BANCO_APP>_runtime` (nunca owner) no seu ambiente.

```powershell
$env:StringsConexao__BancoApp = 'Host=localhost;Port=<PORTA_POSTGRES_DEPURACAO>;Database=<BANCO_APP>;Username=<BANCO_APP>_runtime;Password=<SENHA_RUNTIME>'
dotnet run --project backend/src/App.Api
```

No VS Code, a pasta `.vscode/` é ignorada pelo Git e não vem no repositório: para depurar com F5, crie um perfil local em `.vscode/launch.json` com `envFile` apontando para o arquivo privado `infra/.env.host.local` (também ignorado), que define `StringsConexao__BancoApp`.

A jornada de login com cookie jar (antiforgery → `POST /api/v1/sessions` → `/api/v1/me` → `/api/v1/context` → `DELETE /api/v1/sessions/current`) está em [quickstart.md §5](../specs/001-fullstack-foundation/quickstart.md#5-consumidor-independente--sc-005). Toda rota de acesso exige o header `X-Tenant-Id`.

### Desenvolvimento do frontend

**Quando usar:** desenvolver a interface e rodar seus testes. **Pressupõe:** o Node.js da versão de [frontend/.nvmrc](../frontend/.nvmrc) e, para o `npm run dev`, a API da instalação A no ar na porta 8080 (passo 8 do caminho principal).

```powershell
Set-Location frontend
npm ci                         # instala as dependências do lockfile (e o hook de pré-commit)
npm run dev                    # vite dev com proxy de /api, /openapi e /health para a API local
npm run formatar:verificar     # Prettier
npm run lint                   # ESLint com tipos (inclui regras de hooks, Query e armazenamento)
npm run tipos                  # tsc --noEmit
npm run tipos:verificar        # contrato.gen.ts igual ao gerado do openapi.json (tipos:gerar regenera)
npm run testar                 # Vitest + Testing Library
npm run build                  # vite build + buildId em dist/.vite/id-build.txt
npm run orcamento              # JS inicial ≤ limite de orcamento.json (gzip)
npm run verificar:pastas       # nomes de pasta em inglês (lista fechada)
npm audit --audit-level=high
```

- O `npm run dev` encaminha `/api`, `/openapi` e `/health` para `http://localhost:8080` (API da instalação A); outra origem por `ORIGEM_API_DESENVOLVIMENTO`. O navegador continua vendo uma só origem.
- **Hook de pré-commit (conveniência):** `npm ci` instala husky + lint-staged (`core.hooksPath = frontend/.husky/_`); a cada commit, Prettier e ESLint rodam nos arquivos de `frontend/` que estão no stage, por `node node_modules/...`. `HUSKY=0` desliga a instalação (CI e imagem da API). **O CI é a garantia**; o hook só antecipa as falhas.
- **Orçamento:** o JavaScript do carregamento inicial tem limite em [frontend/orcamento.json](../frontend/orcamento.json), conferido por `npm run orcamento`; regras e como ajustar em [Orçamento do JavaScript inicial](referencia-tecnica.md#orçamento-do-javascript-inicial).

### Testes do backend

**Quando usar:** validar mudanças no backend. **Pressupõe:** o .NET SDK de [global.json](../global.json) e o Docker rodando (os testes de integração sobem PostgreSQL descartável); não depende do caminho principal.

```powershell
dotnet tool restore
dotnet restore backend/Boilerplate.slnx --locked-mode
dotnet build backend/Boilerplate.slnx --no-restore
dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore
dotnet test --solution backend/Boilerplate.slnx --no-restore --minimum-expected-tests 1
```

O runner é o Microsoft.Testing.Platform (`global.json`), por isso use `--solution`. Suítes:

- `Platform.UnitTests`: regras de domínio/aplicação, opções, arquitetura (inclusive referências de módulos e nomes de pasta), validação da composição de módulos e host operacional.
- `Platform.ContractTests`: contrato HTTP, Problem Details, documento OpenAPI servido e entrega da interface (cabeçalhos, cache, fallback).
- `Platform.IntegrationTests`: PostgreSQL real com instalações A e B, sessões, grants, migration, carga isolada, consumidor independente e variantes com e sem o módulo sintético de [backend/tests/Modules/](../backend/tests/Modules/) (exige Docker).

Frontend: testes de unidade e de componentes com Vitest (`npm run testar`) e E2E com Playwright contra a stack real — ver [Desenvolvimento do frontend](#desenvolvimento-do-frontend) e [E2E](#e2e).

O [nuget.config](../nuget.config) da raiz limpa as origens herdadas da máquina (`<clear/>`) e usa somente `nuget.org`; o Central Package Management exige origem única (`NU1507`).

### E2E

**Quando usar:** validar a interface de ponta a ponta no navegador. **Pressupõe:** o Node.js de [frontend/.nvmrc](../frontend/.nvmrc), o PowerShell 7 (`pwsh`) e o Docker; o roteiro sobe a própria stack (a mesma da [stack de exploração](#stack-de-exploração)), sem usar as instalações A e B.

Chromium + axe, contra a stack real, com a API servindo a interface, num projeto Compose isolado (`boilerplate-e2e`, porta 8090):

```powershell
pwsh ./infra/scripts/preparar-acesso-local.ps1    # quickstart §2–§4 e §9 com valores sintéticos gerados
Set-Location frontend
npx playwright install chromium                   # uma vez por máquina
npx playwright test
pwsh ../infra/scripts/preparar-acesso-local.ps1 -Encerrar
```

- O roteiro gera `infra/.env.e2e.local` com senhas aleatórias (nunca impressas), recria só os volumes desse projeto, constrói as imagens, aplica as migrations e cria pelo host operacional, com senha provisória por pipe: o administrador do cliente (`admin.cliente@example.invalid`, `administrador`), a conta de suporte (`suporte@example.invalid`), as contas `usuario` `pessoa.a`, `pessoa.b`, `pessoa.c` e `pessoa.tema` e `pessoa.sem` (perfil inexistente gravado só neste banco local, sem permissão nenhuma). Confere com `acesso revisar` e espera `/health/ready`. Ao Playwright vai apenas `infra/.env.e2e.playwright.local` (origem, tenant, provisórias e definitivas sintéticas). Ambos são ignorados pelo Git e removidos por `-Encerrar`.
- O projeto `primeiro-acesso` do Playwright troca as provisórias pela interface antes da suíte. Os testes chamam `-ReiniciarInativa`/`-ReiniciarAtiva`, `-RevogarSessoes <email>` e `-NovaSenhaProvisoria <email>`. Execução serial; o limite real de login (5/min por IP), o de mutações de contas (10/min por conta) e o de troca de senha (3/min) são respeitados por janelas locais, e o teste do limite de login roda por último.
- Falhas da API (503, 429, 409) são simuladas por [e2e/support/falhasApi.ts](../frontend/e2e/support/falhasApi.ts), interceptando só a rota do cenário.
- Em toda jornada: zero mensagem de CSP no console, todas as requisições na mesma origem, armazenamento do navegador vazio, nenhum service worker e axe sem violações sérias/críticas.

## Problemas frequentes

Procure o sintoma na tabela; as correções que precisam de comando estão nas subseções seguintes.

| Sintoma | Causa provável | Correção |
| :--- | :--- | :--- |
| `docker info` ou `docker compose` falha com erro de conexão ao daemon do Docker | Docker parado | Inicie o Docker Desktop (ou o serviço do Docker Engine), espere `docker info` responder sem erro e repita o passo. |
| Ao subir a `api`: porta já alocada (`port is already allocated`) ou endereço em uso | Outro processo usa a 8080: a instalação B, outra aplicação ou uma API do host | Pare o que usa a porta, ou troque `PORTA_API` em `infra/.env.local` e use a nova porta em `$origemA`. Duas instalações precisam de portas distintas (A em 8080, B em 8081). A stack de exploração usa a 8090. |
| `required variable ... is missing a value` ao rodar `docker compose` | Variável obrigatória sem valor no arquivo privado (o Compose usa `${VAR:?}`); `infra/.env.example` sozinho não sobe nada | Defina a variável em `infra/.env.local` (a tabela de variáveis está na [referência técnica](referencia-tecnica.md#variáveis-da-instalação)). Pelo caminho principal, o passo 3 já gera todas; refaça-o se o arquivo veio de uma cópia antiga do exemplo (faltam `LOGIN_AGENDADOR` e `SENHA_AGENDADOR`). |
| Linha `Failed executing DbCommand ... __EFMigrationsHistory` durante o passo 5, e a migration termina em `Done.` | Banco vazio: o EF Core procura a tabela de histórico, não a encontra e a cria | Nada a fazer: é esperado na primeira execução. |
| Repetir o passo 5 não aplica nada | A migration já foi aplicada neste banco | Nada a fazer: o EF informa que não há migration pendente. Para começar de novo, [recrie o banco](#recriar-o-banco-local-do-zero). |
| A migration ou a readiness recusa o banco por histórico de migrations desconhecido, ou a migration falha citando o grupo do agendador ausente | Banco criado por uma versão anterior da migration inicial, ou volume criado antes do login do agendador existir | [Recrie o banco](#recriar-o-banco-local-do-zero) e reaplique a migration (passo 5). |
| `Cannot load library libgssapi_krb5.so.2` na saída dos comandos de conta | O driver do PostgreSQL procura Kerberos e não encontra | Inofensivo: ignore. A conexão segue com usuário e senha. |
| A tela diz "Email ou senha inválidos..." | Senha ou e-mail errados, Caps Lock ligado, ou conta bloqueada ou desativada (a mensagem é a mesma de propósito) | Veja [Senha recusada e conta bloqueada](#senha-recusada-e-conta-bloqueada). |
| A sessão cai ou a tela pede entrar de novo ao alternar entre duas instalações, ou entre o frontend em desenvolvimento e a API | Cookies não são isolados por porta: instalações e `npm run dev` em `localhost` compartilham os mesmos cookies de sessão | Use um perfil de navegador por instalação (ou uma janela anônima por vez) e, nas chamadas de linha de comando, cookie jars separados. |

### Recriar o banco local do zero

O `init-db.sh` só roda na criação do volume. Em ambiente **local e descartável**:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local down --volumes
```

Isso apaga dados e key ring locais da instalação A. Nunca faça isso com dados de cliente.

### Senha recusada e conta bloqueada

A tela diz só "Email ou senha inválidos. Se o problema continuar, fale com o administrador da sua empresa.": a mesma mensagem vale para senha errada, conta inexistente, bloqueada ou desativada. Confira o e-mail e o Caps Lock. Cinco senhas erradas bloqueiam a conta por 15 minutos, e o login aceita cinco tentativas por minuto (acima disso, espere um minuto).

Em vez de insistir, redefina a senha (mesmo cuidado do passo 6 do caminho principal: sem acentos nem `~ ^ ´ ¨ "`). A redefinição também desfaz o bloqueio, e a senha volta a ser provisória: a tela pede a troca de novo. Use o `idUsuario` guardado no passo 7:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations conta redefinir-senha --id-tenant $tenantA --id-ambiente $ambienteA --id-usuario $idUsuarioA
```

Esperado: um JSON com `"resultado":"sucesso"`. Se fechou a janela do PowerShell, defina de novo as variáveis do passo 2 e o `$idUsuarioA` (o `idUsuario` está no JSON do passo 6, ou na saída do `acesso revisar` do passo 7).
