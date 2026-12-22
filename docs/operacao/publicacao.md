# Publicação de uma empresa no Dokploy (L4)

**Para quem**: o mantenedor (ou outro operador) que já concluiu a
[preparação do ambiente](preparacao-ambiente.md).
**Resultado**: uma empresa (instalação) publicada em `https://<letra>.hml.<seu-dominio>` com a
versão validada pelo CI, cópias automáticas e as contas da empresa (administrador do cliente e
suporte do mantenedor) prontas; e o roteiro para
**atualizar** uma empresa publicada com recuperação em caso de falha.

> **Regra de ouro**: segredo nenhum vai para o repositório, para o chat ou para print. Valores
> reais ficam no Dokploy (aba Environment) e no registro privado (Bitwarden). Neste guia eles
> aparecem como `<...>`. A VPS é acessada só pelo mantenedor: quem acessa o host lê os segredos
> do `.env` do Compose.

Decisões de referência: [ADR 0008](../adr/0008-publicacao-e-recuperacao-no-dokploy.md) e
[research D40–D51](../../specs/001-fullstack-foundation/research.md#d40--topologia-de-publicação-no-dokploy-homologação).
Restauração e ensaios: [recuperacao.md](recuperacao.md).

## Visão geral

| # | Passo | Onde |
|---|---|---|
| 1 | Pré-requisitos e versão a publicar | GitHub, Dokploy |
| 2 | Registro da instalação (fora da VPS) | Bitwarden |
| 3 | Serviço Compose Raw | Dokploy |
| 4 | Variáveis | Dokploy → Environment |
| 5 | Certificado de proteção de dados | SSH |
| 6 | Primeiro Deploy e primeira migration | Dokploy + SSH |
| 7 | Contas da empresa (administrador e suporte) | SSH |
| 8 | Domínio com HTTPS, reativação e rede do proxy | Dokploy |
| 9 | Cópias, avisos e limpeza semanal de sessões | Dokploy ([recuperacao.md](recuperacao.md)) |
| 10 | Verificações | navegador, `curl`, Dokploy |
| — | [Atualizar uma empresa](#atualizar-uma-empresa) | Dokploy + SSH |

Publique **A** do começo ao fim e só depois **B**. Cada empresa tem o próprio Compose, banco,
segredos, certificado, bucket e Destination; nada é compartilhado (ADR 0001).

---

## 1. Pré-requisitos e versão a publicar

1. Itens do [quickstart §13](../../specs/001-fullstack-foundation/quickstart.md#13-l4--pré-requisitos-fornecidos-pelo-mantenedor)
   conferidos (o [§9 da preparação](preparacao-ambiente.md#9-conferência-final) marcado).
2. Versão: no GitHub, **Actions → Publicação de imagens**, a execução verde do commit da `main`
   a publicar. O resumo do job `Imagens (GHCR)` mostra a tag `sha-<12 hex>`; anote-a como
   `<tag>`, **com** o prefixo `sha-` (sem ele, o Deploy falha no pull). Os quatro pacotes
   (`bps-api`, `bps-migrations`, `bps-operations`, `bps-postgres`) devem estar **Private**: na
   v1 eles nasceram públicos ([preparação §8](preparacao-ambiente.md#8-leitura-do-registro-de-imagens-github),
   passo 4). Confira sempre que surgir um pacote novo.
3. Arquivos da mesma versão: abra o commit da tag no GitHub e mantenha à mão
   `infra/dokploy/compose.publicacao.yaml` e `infra/dokploy/.env.publicacao.example` **desse
   commit** (não da `main` atual).
4. Registro de imagens no Dokploy (uma vez por VPS), com os campos da
   [preparação §8](preparacao-ambiente.md#8-leitura-do-registro-de-imagens-github), passo 5
   (**Registry URL** `ghcr.io`; com ele vazio, o Dokploy tenta o Docker Hub). O token clássico só
   com `read:packages` basta (conferido na homologação, embora a doc do Dokploy cite
   `write:packages`).

## 2. Registro da instalação (fora da VPS)

Na pasta da empresa no Bitwarden (`<projeto>-a`, `<projeto>-b`), crie uma anotação segura com os
itens abaixo (data-model §10.7). Sem eles não é possível reconstruir a empresa se a VPS for
perdida.

**Atalho:** `pwsh ./infra/scripts/gerar-valores-empresa.ps1 -Sufixo b -NomeOperador <nome> -Copiar`
gera de uma vez `IdTenant`, `IdAmbiente`, `NomeExibicaoTenant`, `BANCO_APP`, as cinco senhas e os
logins do operador e do agendador, e imprime o bloco pronto para colar na anotação segura. Ele não grava arquivo;
limpe a área de transferência depois de colar. A tabela abaixo explica cada item (e como obtê-lo
sem o script).

| Item | Como obter |
|---|---|
| `IdTenant`, `IdAmbiente` | UUIDs novos: `cat /proc/sys/kernel/random/uuid` (na VPS) ou `[guid]::NewGuid()` (PowerShell) |
| `NomeExibicaoTenant` | nome curto da empresa, ex.: `Cliente A (Homologacao)` |
| `BANCO_APP` | `^[a-z][a-z0-9_]{0,40}$`, ex.: `appdb_cliente_a` |
| Endereço `hml` | `https://a.hml.<seu-dominio>` |
| `SENHA_SUPERUSUARIO_POSTGRES`, `SENHA_OWNER`, `SENHA_RUNTIME` | só letras e dígitos: `openssl rand -hex 24` |
| `LOGIN_OPERADOR_ACESSO` e `SENHA_OPERADOR_ACESSO` | login individual, ex.: `appdb_cliente_a_op_<nome>`; senha como acima |
| `LOGIN_AGENDADOR` e `SENHA_AGENDADOR` | a partir da v2: login individual `<BANCO_APP>_agendador_<n>` (ex.: `appdb_cliente_a_agendador_1`), distinto do login do operador; senha como acima |
| Token do bot e id do chat do Telegram (aviso da limpeza, v2) | já guardados (🔐 `<projeto>-infra`, [preparação §7](preparacao-ambiente.md#7-aviso-no-telegram)); não repita na anotação da empresa |
| Chave do R2 da empresa | já guardada na [preparação §6.3](preparacao-ambiente.md#63-tokens-de-acesso-um-por-bucket) |
| Credencial de leitura do registro de imagens | já guardada (🔐 `<projeto>-infra`) |

A chave e o certificado de proteção de dados **não** entram no registro: numa VPS nova gera-se
outro certificado e todos os usuários entram de novo.

## 3. Serviço Compose Raw

1. Dokploy → **Projects** → projeto `<projeto>` (crie se não existir) → **Create Service →
   Compose**. Nome `<projeto>-a` (ou `<projeto>-b`).
2. Aba **General**: provedor **Raw**; cole o conteúdo de `compose.publicacao.yaml` do commit da
   versão; **Save**. Anote o **App Name** gerado pelo Dokploy (ex.: `<projeto>-<projeto>a-xxxxxx`;
   confira com `ls /etc/dokploy/compose/` na VPS): é o `<appName>` usado nos comandos por SSH e
   no prefixo das cópias. O diretório do Compose na VPS é `/etc/dokploy/compose/<appName>/code`.
3. Aba **Advanced**: ligue **Isolated Deployments** e **Save**, **antes do primeiro Deploy**. O
   Dokploy v0.31.7 o marca como *Deprecated*, mas ele funciona: cria a rede `<appName>`, liga os
   serviços a ela (sem `dokploy-network`) e conecta o Traefik a cada Deploy. Na empresa B,
   ligado antes do primeiro Deploy, a `api` ficou só na rede da empresa. Se a conferência do
   passo 8 mostrar `dokploy-network`, use o caminho manual descrito lá.
4. Ainda **não** clique em Deploy.

> **O `<appName>` real só vale depois do Save e ganha um sufixo** (ex.: o formulário mostrava
> `<projeto>-<projeto>b`, mas o serviço ficou `<projeto>-<projeto>b-xxxxxx`). Confira-o na aba General ou
> no log do primeiro Deploy **antes** de criar a pasta `files` (§5) e de rodar comandos por SSH;
> uma pasta criada com o nome errado não é encontrada pelo Compose.

O arquivo não tem `build:`, `ports:` nem bind mount (o Backend CI confere). O certificado chega
por `secrets:` lidos de `../files/` (passo 5).

## 4. Variáveis

Aba **Environment**: cole o `.env.publicacao.example` do commit da versão e preencha com o
registro do passo 2:

- `REGISTRO_IMAGENS=ghcr.io/<dono-do-repositorio>` (minúsculas, **o dono exato do repositório**:
  um dono errado dá `not found` no Deploy; confira com `docker images | grep bps-`) e
  `VERSAO_IMAGEM=<tag>` (com `sha-`, copiada do resumo do CI);
- identidade (`CodigoAplicacao`, `IdAmbiente`, `IdTenant`, `NomeExibicaoTenant`, `BANCO_APP`);
- segredos (`SENHA_*`, `LOGIN_OPERADOR_ACESSO`, e a partir da v2 `LOGIN_AGENDADOR`);
- a partir da v2, `AvisoFalha__TokenBotTelegram` e `AvisoFalha__IdChatTelegram` (o bot e o chat da
  [preparação §7](preparacao-ambiente.md#7-aviso-no-telegram)). Só o serviço `agendador` os
  recebe; vazios, a limpeza agendada roda sem aviso de falha (o log do job mostra
  `[AVISO_FALHA_NAO_CONFIGURADO]`);
- `EstadoTenant=Inativo` (a empresa só fica `Ativo` no passo 8);
- `REDE_PROXY_CIDR` **vazio** por enquanto; **é obrigatório preenchê-lo no passo 8** (sem ele o
  login da interface falha);
- `Migracoes__PermitirInicializarBancoVazio=false` (a autorização da primeira migration vai só na
  linha de comando do passo 6).

Digite os valores **sem aspas**: o Dokploy já grava `"…"` no `.env` e a `operations` recusa UUID
com aspas.

**Save**. O Dokploy grava esses valores em `/etc/dokploy/compose/<appName>/code/.env`.

## 5. Certificado de proteção de dados

Um certificado PKCS#12 **por empresa** protege o key ring da API fora de `Development`. Ele não
sai da VPS e não entra nas cópias. Como o arquivo é binário (o editor de File Mount do Dokploy é
de texto), ele é gerado por SSH direto na pasta `files` do Compose, que o arquivo referencia como
`../files/protecao-dados.pfx` e `../files/protecao-dados.senha`:

```bash
ssh root@<IP-da-VPS>
mkdir -p /etc/dokploy/compose/<appName>/files
cd /etc/dokploy/compose/<appName>/files
umask 077
openssl rand -hex 32 > protecao-dados.senha
openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes \
  -subj "/CN=<appName>-protecao-dados" -keyout chave.pem -out certificado.pem
openssl pkcs12 -export -inkey chave.pem -in certificado.pem \
  -out protecao-dados.pfx -passout file:protecao-dados.senha
shred -u chave.pem && rm -f certificado.pem
# 1654 é o usuário não-root (app) da imagem bps-api.
chown 1654:1654 protecao-dados.pfx protecao-dados.senha
chmod 400 protecao-dados.pfx protecao-dados.senha
ls -l
```

Esperado: dois arquivos, dono `1654`, permissão `-r--------`. O Deploy preserva a pasta `files`
(conferido na homologação); ela só é apagada ao excluir o serviço Compose. O certificado de uma
empresa nunca é copiado para outra, nem para o Compose de ensaio.

## 6. Primeiro Deploy e primeira migration

1. Dokploy → **Deploy**. Sobem `postgres` (com `init-db.sh`: banco, roles técnicas, login do
   operador e, a partir da v2, grupo `<BANCO_APP>_agendador` e login do agendador), `api` (inativa;
   a readiness fica 503 até a migration) e, a partir da v2, `agendador` (ocioso, à espera do job
   do §9).
   Em todo comando por SSH, comece com `cd /etc/dokploy/compose/<appName>/code` (o Deploy recria
   a pasta e o terminal antigo pode ficar com `getwd: no such file`). O arquivo é o
   `docker-compose.yml` padrão: o `-f` não é necessário.

   **Imagens `migrations` e `operations`**: o Deploy só baixa `postgres` e `api`. Antes da
   migration, confira com `docker images | grep bps-`. Se faltar alguma com a `<tag>`, os
   comandos dão `unauthorized`: baixe-as com o login temporário descrito no
   [início da recuperação](recuperacao.md) (`docker login ghcr.io`, `pull` dos profiles,
   `docker logout`). Não conte com o cache: na homologação, as imagens sumiram do host entre um
   ensaio e outro.
2. Por SSH, no diretório do Compose, a primeira migration, **com a inicialização de banco vazio
   autorizada só nesta execução**:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env --profile migrations run --rm \
     -e Migracoes__PermitirInicializarBancoVazio=true \
     migrations dotnet ef database update --no-build --configuration Release \
     --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext \
     -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
   ```

   Esperado: `[AplicacaoIniciada] … VersaoImagem=<tag>; Ambiente=Production`,
   `Applying migration '…_EsquemaInicialAcessoTenant'` (a partir da v2, seguida de
   `'…_PermissoesAgendadorSessoes'`) e `Done.`. Um `SELECT` com falha em
   `__EFMigrationsHistory` antes do `Applying` é esperado no banco vazio.
3. Repetir o comando **sem** o `-e …=true` deve dizer `No migrations were applied`.

Nunca deixe `Migracoes__PermitirInicializarBancoVazio=true` na aba Environment.

## 7. Contas da empresa

A partir da L5 as permissões vêm só do perfil (`administrador` ou `usuario`) e não há mais
`permissao conceder`. Cada empresa nasce com duas contas, criadas pelo host operacional com a
instalação ainda **inativa** (a senha é pedida no terminal, sem eco; nunca vai para argumento):

1. o **administrador do cliente** (`--perfil administrador`): a senha digitada é provisória
   (vale 7 dias) e vai ao cliente por canal próprio, nunca pelo repositório nem pelo chat;
2. a **conta de suporte do mantenedor** naquela empresa (`--perfil administrador --suporte`): a
   senha provisória fica no cofre do mantenedor (Bitwarden), fora do repositório.

```bash
cd /etc/dokploy/compose/<appName>/code
docker compose -p <appName> --env-file .env --profile operations run --rm operations \
  conta criar --id-tenant <IdTenant> --id-ambiente <IdAmbiente> \
  --email <email-do-administrador> --nome-exibicao "<Nome do administrador>" --perfil administrador
docker compose -p <appName> --env-file .env --profile operations run --rm operations \
  conta criar --id-tenant <IdTenant> --id-ambiente <IdAmbiente> \
  --email suporte-<letra>@exemplo.invalido --nome-exibicao "Suporte" --perfil administrador --suporte
```

Esperado: `"resultado":"sucesso"` nas duas saídas. Na homologação use só dados fictícios
(`exemplo.invalido`). `--suporte` sem `--perfil administrador` é recusado
(`SUPORTE_EXIGE_ADMINISTRADOR`); perfil fora do catálogo, `PERFIL_DESCONHECIDO`.

Confira com `acesso revisar` (instalação inativa):

```bash
docker compose -p <appName> --env-file .env --profile operations run --rm operations \
  acesso revisar --id-tenant <IdTenant> --id-ambiente <IdAmbiente>
```

Esperado: exatamente duas contas, ambas com `perfil` `administrador`, `perfilConhecido` `true`
e `senhaProvisoria` `pendente`, e só uma com `contaSuporte` `true`. Essa saída tem email e
nome: confira na tela e **não** a copie para checkpoint, chat ou print.

No primeiro login de cada conta a interface pede a troca da senha provisória (“Troque sua
senha”); até lá, a conta só consegue trocar a senha ou sair. Provisória vencida: a entrada
recusa com “Sua senha provisória venceu…” e a solução é `conta redefinir-senha` (nova
provisória).

- **Senha**: de 12 a 128 caracteres, com maiúscula, minúscula, número e símbolo. Fora disso, a
  resposta é `SENHA_FORA_DA_POLITICA`, e a tentativa fica no histórico como `Falha`.
- A linha `Cannot load library libgssapi_krb5.so.2` na saída é ruído do driver do PostgreSQL e
  não afeta o resultado.
- Para ler os ids do `.env` sem as aspas que o Dokploy grava:
  `grep -E '^(IdTenant|IdAmbiente)=' .env | tr -d '"'`.

## 8. Domínio com HTTPS, reativação e rede do proxy

1. Confira o DNS (`getent hosts <endereço>` deve dar o IP da VPS). Aba **Domains** → **Add Domain**:
   host `a.hml.<seu-dominio>`, **Service Name `api`** (selecione na lista; se vier vazia, use o
   ícone de atualizar; o campo vazio salva sem erro e a rota não funciona), porta `8080`, path
   `/`, **HTTPS** ligado com **Let's Encrypt** → **Save**. Não faça Deploy ainda.
2. **Rede e proxy, antes de reativar.** Com o **Isolated Deployments** ligado antes do primeiro
   Deploy (§3), a rede da empresa se chama `<appName>` (sem `_default`) e o Dokploy conecta o
   Traefik a ela em todo Deploy. Por SSH, confira e leia a sub-rede:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker inspect $(docker compose -p <appName> ps -q api) \
     --format '{{range $rede, $c := .NetworkSettings.Networks}}{{$rede}} {{end}}'
   docker network inspect <appName> --format '{{range .IPAM.Config}}{{.Subnet}}{{end}}'
   ```

   A `api` deve estar **só** em `<appName>`. Se aparecer também `dokploy-network`, o recurso não
   bastou: use o caminho manual (final deste passo).
3. Aba **Environment**, num único **Save**: `REDE_PROXY_CIDR=<sub-rede>` (ex.: `172.20.0.0/16`) e
   `EstadoTenant=Ativo` → **Save** → **Deploy**. Grave a sub-rede no registro da instalação.

   > **`REDE_PROXY_CIDR` é obrigatório para a interface funcionar.** Vazio, a API não processa
   > `X-Forwarded-Proto`: `health` responde 200, mas o login falha com “Ocorreu um erro
   > inesperado” (500 em `/api/v1/antiforgery-token`). Além disso, o limite de 5 logins/min
   > passaria a valer para a empresa inteira, não por cliente.
4. **Conferir que foi aplicado** (o Dokploy grava vazio como `""`, o que passa despercebido):

   ```bash
   grep '^REDE_PROXY_CIDR=' .env
   docker exec <appName>-api-1 printenv REDE_PROXY_CIDR
   curl -s https://<endereço>/health/ready; echo
   docker network inspect dokploy-traefik --format '{{range $r,$c := .NetworkSettings.Networks}}{{$r}} {{end}}'
   ```

   Os dois primeiros devem mostrar a sub-rede; o Traefik deve listar `<appName>`. Se o Deploy
   recriar a rede e a sub-rede mudar, atualize a variável e faça Deploy de novo.

**Caminho manual (só se a `api` continuar na `dokploy-network`, como acontece quando o Isolated
Deployments não foi ligado antes do primeiro Deploy).** Sem o recurso, a rede da empresa se chama
`<appName>_default`:

1. `docker network connect <appName>_default dokploy-traefik`, **antes** do passo 2;
2. **Advanced → Networks** → serviço `api` → **Detach dokploy-network** → **Save** → **Deploy**;
3. `REDE_PROXY_CIDR` = sub-rede de `<appName>_default`
   (`docker network inspect <appName>_default --format '{{range .IPAM.Config}}{{.Subnet}}{{end}}'`),
   e a conferência do passo 4 com `<appName>_default` no lugar de `<appName>`.

Esse caminho **não é declarativo**: o `network connect` se perde se o Traefik ou a rede for
recriado (a empresa passa a responder erro do proxy) e tem de ser repetido. A empresa A da
homologação usa esse caminho (fragilidade aceita, porque ela será excluída antes da produção).

## 9. Cópias e avisos

1. Destination e as três rotinas de cópia da empresa:
   [recuperacao.md §2](recuperacao.md#2-cópias-no-r2-por-empresa). A sonda do token já foi
   feita na [preparação §6.3](preparacao-ambiente.md#63-tokens-de-acesso-um-por-bucket).
2. **Regras de expiração** no bucket da empresa, agora que o `<appName>` existe
   ([preparação §6.4](preparacao-ambiente.md#64-regras-de-expiração-segunda-barreira-de-retenção)),
   com o prefixo `<appName>_postgres/<rotina>/`.
3. **Run manual backup** de cada rotina: o objeto aparece em `<appName>_postgres/<rotina>/` no
   bucket **da própria empresa**, e o Telegram recebe “Database Backup Successful”.
4. Aviso de falha provocado uma vez: [recuperacao.md §3](recuperacao.md#3-avisos-de-falha).

### Limpeza semanal de sessões (a partir da v2)

O serviço `agendador` fica ativo e ocioso; o Schedule Job do Dokploy executa a limpeza dentro dele
(`docker exec`), com o login do agendador, que só consegue `sessao limpar`. Nenhuma
credencial de operador humano chega a esse container.

1. Confira que o grupo e o login existem e que o container está de pé:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env ps agendador
   docker compose -p <appName> --env-file .env exec postgres \
     psql -U postgres -d <BANCO_APP> -Atc "SELECT rolname FROM pg_roles WHERE rolname LIKE '<BANCO_APP>_agendador%' ORDER BY 1"
   ```

   Esperado: `agendador` em execução; `<BANCO_APP>_agendador` e `<LOGIN_AGENDADOR>`.
2. Dokploy → Compose da empresa → **Schedules** → **Add Schedule** (formulário “Create Schedule”):
   - **Service Name** `agendador`; **Task Name** `limpeza-sessoes`; **Description**
     `Limpeza semanal de sessões expiradas (segunda 07:00 UTC)`;
   - **Schedule** `Custom` com `0 7 * * 1` (segunda-feira, 07:00 UTC); **Timezone** `UTC`
     (padrão); **Shell Type** `Bash`; **Enabled** ligado;
   - **Command**:

     ```bash
     dotnet /app/Platform.Operations.dll sessao limpar --id-tenant "$IdTenant" --id-ambiente "$IdAmbiente"
     ```

     As variáveis `$IdTenant` e `$IdAmbiente` são do próprio container (vêm da aba Environment);
     não digite os valores.
3. **Run** manual uma vez (▶; o log fica em **View** na lista de execuções). Esperado: JSON com
   `"resultado":"sucesso"`, `"papelExecutor":"Agendador"` e `"loginOperador":"<LOGIN_AGENDADOR>"`.
   Sem as variáveis do aviso, aparece antes `[AVISO_FALHA_NAO_CONFIGURADO]`: preencha-as (§4) e
   faça Deploy. Falhas vistas na homologação (cada uma também gera o aviso):

   | Saída | Causa | O que fazer |
   |---|---|---|
   | `AUTORIZACAO_NEGADA` “O usuário conectado … não coincide com o login autorizado” | caractere a mais no valor de `LOGIN_AGENDADOR` (um `;` digitado: a conexão passa, porque o Npgsql ignora `;;`, mas a comparação exata recusa) | conferir com `grep -n '^LOGIN_AGENDADOR=' .env \| cat -A`; corrigir na aba Environment → **Save** → **Deploy** |
   | `ALVO_DIVERGENTE` `28P01: password authentication failed` | a senha gravada pelo passo privilegiado difere da `SENHA_AGENDADOR` do Environment (colagem errada no prompt) | conferido que o Environment tem a senha do registro, reenviá-la ao script pelo `.env`, sem colagem e sem Deploy (bloco abaixo) |

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   awk '/^SENHA_AGENDADOR=/{v=substr($0,index($0,"=")+1); gsub(/^"|"$/,"",v); printf "%s\n", v}' .env \
     | docker exec -i <appName>-postgres-1 bps-preparar-agendador.sh <LOGIN_AGENDADOR>
   ```
4. O login do agendador não serve para mais nada (`conta criar` pede a senha da conta nova: o
   `</dev/null` evita a espera, porque a negação vem antes):

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   dc() { docker compose -p <appName> --env-file .env "$@"; }
   dc exec -T agendador sh -c 'dotnet /app/Platform.Operations.dll acesso revisar --id-tenant "$IdTenant" --id-ambiente "$IdAmbiente"'
   dc exec -T agendador sh -c 'dotnet /app/Platform.Operations.dll conta criar --id-tenant "$IdTenant" --id-ambiente "$IdAmbiente" --email teste-agendador@exemplo.invalid --nome-exibicao Teste --perfil usuario </dev/null'
   dc exec -T postgres psql -U postgres -d <BANCO_APP> -XtA -c "
     SELECT \"RegistradaEm\" || '|' || \"TipoOperacao\" || '|' || \"Resultado\" || '|' || \"PapelExecutor\"
       FROM access.operacoes_acesso ORDER BY \"RegistradaEm\" DESC LIMIT 3"
   ```

   Esperado: os dois comandos `negado` / `AUTORIZACAO_NEGADA` (“O papel 'Agendador' … não executa
   a operação …”), saída 1; no histórico, a limpeza do passo 3 no topo e nenhum registro das negações.

Uma falha da limpeza agendada (conexão, senha errada, retenção inválida, erro no banco) envia ao
Telegram `Falha na limpeza agendada de sessões — tenant <IdTenant>, código <CODIGO>, operação
<idOperacao>`, sem segredo. Se o envio falhar, o log do job mostra `[AVISO_NAO_ENVIADO]` com o
motivo (status HTTP ou tempo limite), e o job termina com falha do mesmo jeito.

## 10. Verificações

Do [quickstart §15](../../specs/001-fullstack-foundation/quickstart.md#15-l4--primeira-publicação-v1-e-cópias),
registrando cada resultado no checkpoint:

- [ ] Dokploy com `VERSAO_IMAGEM=<tag>` igual ao commit; **Logs** da `api` com
      `Aplicação iniciada. VersaoImagem: <tag>; Ambiente: Production`; nenhuma resposta anônima
      mostra a versão.
- [ ] `curl -sI http://a.hml.<seu-dominio>/` → `308` para `https://`.
- [ ] `curl -sI https://a.hml.<seu-dominio>/` → `Strict-Transport-Security: max-age=31536000`
      (sem `includeSubDomains`/`preload`), `X-Robots-Tag: noindex, nofollow`; certificado
      Let's Encrypt válido.
- [ ] `REDE_PROXY_CIDR` aplicado: `docker exec <appName>-api-1 printenv REDE_PROXY_CIDR` mostra
      a sub-rede (§8, passo 4).
- [ ] `curl -s https://a.hml.<seu-dominio>/health/live` e `/health/ready` → 200 (use `GET`: com
      `curl -I` a rota responde 404).
- [ ] **Login pela interface**: a conta de suporte entra com a senha provisória, troca a senha
  em “Troque sua senha” e chega a “Meu acesso”. “Ocorreu um erro
      inesperado” (500 em `/api/v1/antiforgery-token`) indica `REDE_PROXY_CIDR` vazio.
- [ ] Seis logins inválidos de uma rede → o sexto recebe 429; de **outra rede de verdade** (celular
      em dados móveis, não no mesmo Wi-Fi do PC) ainda 401. Na mesma rede dá falso negativo.
- [ ] **Restart** de `api` e de `postgres` no Dokploy preserva contas, concessões e a sessão em uso.
- [ ] Três rotinas de cópia ativas e as três regras de expiração com o prefixo do `<appName>`;
      cópia manual em `<appName>_postgres/diaria/` no bucket da empresa; sonda do token aprovada
      (o token de A é negado no bucket de B).
- [ ] Aviso de falha de cópia provocado e recebido no Telegram sem segredo
      ([recuperacao.md §3](recuperacao.md#3-avisos-de-falha)).

---

## Atualizar uma empresa

Uma empresa por vez; as outras não param. Antes de uma atualização **com migration**, faça
um ensaio de restauração ([recuperacao.md §6](recuperacao.md#6-ensaio-de-restauração)).
Registre no checkpoint o horário de início e fim da pausa.

**Sem parar nada**

0. **Retrato de antes** (dados e privilégios), para a conferência do passo 8. Sem segredo na
   saída; os arquivos ficam em `/root` na VPS:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env exec -T postgres bps-impressao-banco.sh \
     > /root/<appName>-dados-antes.txt
   docker compose -p <appName> --env-file .env exec -T postgres psql -U postgres -d <BANCO_APP> -XtA -c "
     SELECT grantee || '|' || table_schema || '.' || table_name || '|' || string_agg(privilege_type, ',' ORDER BY privilege_type)
       FROM information_schema.role_table_grants
      WHERE grantee IN ('<BANCO_APP>_runtime', '<BANCO_APP>_operador')
      GROUP BY grantee, table_schema, table_name ORDER BY 1" > /root/<appName>-privilegios-antes.txt
   wc -l /root/<appName>-*-antes.txt
   ```

1. Confira a cópia `diaria` mais recente da empresa no bucket (`<appName>_postgres/diaria/`) e
   garanta no host **as quatro imagens da tag nova e as quatro da tag em uso** antes da pausa, com
   o login temporário:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker login ghcr.io -u <usuario-github>
   VERSAO_IMAGEM=<tag-nova> docker compose -p <appName> --env-file .env \
     --profile migrations --profile operations pull
   docker compose -p <appName> --env-file .env --profile migrations --profile operations pull
   docker logout ghcr.io
   docker images --format '{{.Repository}}:{{.Tag}}' | grep -E '<tag-nova>|<tag-em-uso>' | sort
   ```

   Esperado: oito imagens (`bps-api`, `bps-migrations`, `bps-operations`, `bps-postgres` em cada
   tag). O `VERSAO_IMAGEM=` da linha de comando prevalece sobre o `.env`, que continua com a tag
   em uso. Com as imagens no host, a pausa fica menor e a migration do passo 5 não falha com
   `unauthorized`. As imagens da tag em uso são as da recuperação (b): `bps-migrations` e
   `bps-operations` não ficam presas a container e **somem do host** numa limpeza de imagens
   (na Phase 34, as da v1 já não estavam lá quando a recuperação (b) precisou delas).
2. Se a versão nova exigir o passo privilegiado, execute-o agora, ainda sem pausa. Na **v2**
   (agendador): gere `LOGIN_AGENDADOR` e `SENHA_AGENDADOR` (§2; guarde-os no registro) e
   crie grupo e login no container `postgres` da empresa, como superusuário:

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker exec -it <appName>-postgres-1 bps-preparar-agendador.sh <LOGIN_AGENDADOR>
   # a senha é pedida sem eco; nunca vai para argumento nem para o histórico do shell
   ```

   Rode este comando **sozinho**, nunca colado junto com outros: as linhas coladas depois dele
   viram a resposta do prompt de senha. Esperado: `OK <BANCO_APP>_agendador e login
   <LOGIN_AGENDADOR> prontos (…)`, sem senha. Confira o grupo e o `CONNECT`:

   ```bash
   docker compose -p <appName> --env-file .env exec -T postgres psql -U postgres -XtA -c \
     "SELECT 'connect_agendador=' || has_database_privilege('<BANCO_APP>_agendador', '<BANCO_APP>', 'CONNECT')"
   ```

   Esperado: `connect_agendador=true`. O script é idempotente (rodar de novo troca a senha pela
   que for digitada: use sempre a do registro) e recusa `LOGIN_PROIBIDO` para role técnica, login
   do operador ou membro do grupo do operador. As roles são do cluster: a cópia
   `pre-atualizacao` do passo 4 não as contém, e elas sobrevivem a uma restauração; o `CONNECT`
   e o `USAGE`, não, porque a promoção cria um banco novo. Depois de uma recuperação (b), repita
   este passo antes de tentar de novo. Sem esse passo, a migration do passo 5 falha (“Role …
   ausente: crie o grupo do agendador pelo passo privilegiado …”) e vale a recuperação (a).

**Pausa** (início do cronômetro)

3. Pare a API da empresa (o endereço passa a responder só o erro genérico do proxy):

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env stop api
   ```

4. Cópia **pré-atualização**: Dokploy → **Backups** → rotina `pre-atualizacao` → **Run manual
   backup**; confira o objeto em `<appName>_postgres/pre-atualizacao/` no bucket da empresa.
5. Migration com a imagem **nova**, por SSH:

   ```bash
   VERSAO_IMAGEM=<tag-nova> docker compose -p <appName> --env-file .env --profile migrations run --rm \
     -e EstadoTenant=Inativo \
     migrations dotnet ef database update --no-build --configuration Release \
     --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext \
     -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
   ```

6. Aba **Environment**: `VERSAO_IMAGEM=<tag-nova>` (e variáveis novas da versão); aba **General**:
   cole o `compose.publicacao.yaml` do commit novo se ele mudou → **Save** → **Deploy**. Aguarde
   `/health/ready` 200 e confira a versão:

   ```bash
   docker logs <appName>-api-1 2>&1 | grep -i 'VersaoImagem' | tail -1
   ```

   Esperado: `Aplicação iniciada. VersaoImagem: <tag-nova>; Ambiente: Production`.
   **Fim da pausa** (registrar). Na **v2**, as variáveis novas são `LOGIN_AGENDADOR`,
   `SENHA_AGENDADOR`, `AvisoFalha__TokenBotTelegram` e `AvisoFalha__IdChatTelegram` (§4); o
   Compose novo é obrigatório (serviço `agendador`). Digite as variáveis sem nada depois do valor
   e confira com `grep -nE '^(LOGIN_AGENDADOR|VERSAO_IMAGEM|EstadoTenant)=' .env | cat -A` (um `;`
   ou espaço aparece antes do `$` final). Mudar `LOGIN_AGENDADOR`/`SENHA_AGENDADOR` depois
   recria também o `postgres` no Deploy (alguns segundos fora do ar).
7. Na **v2**, depois da pausa: Schedule Job da limpeza semanal e **Run** de conferência
   ([§9, limpeza semanal](#limpeza-semanal-de-sessões-a-partir-da-v2)).
8. **Conferência**: repita os dois comandos do passo 0 gravando em `…-depois.txt` e compare:

   ```bash
   diff /root/<appName>-dados-antes.txt /root/<appName>-dados-depois.txt
   diff /root/<appName>-privilegios-antes.txt /root/<appName>-privilegios-depois.txt
   ```

   Esperado: privilégios sem diferença; nos dados, só a linha de
   `foundation.__EFMigrationsHistory` (uma migration a mais) e, se o **Run** do passo 7 já
   rodou, `access.operacoes_acesso` com um registro a mais. Qualquer outra diferença: pare e
   registre antes de seguir.

### Atualização para a L5 (perfis e administração de contas)

A L5 traz a migration `PerfisAdministracaoContas`: cada conta recebe o perfil `usuario`, as
concessões individuais (`permissoes_usuario`) deixam de existir e a CLI troca `permissao
conceder/revogar` por perfis. Siga o roteiro acima (passos 0 a 8) com estes acréscimos:

1. **Dentro da pausa** (depois do passo 3, com a API parada, e antes da cópia do passo 4), ainda
   com a imagem anterior: `acesso revisar` (lista contas e concessões) e anote **só a
   contagem** de contas ativas e quais contas são as de administração; a saída tem email e nome
   e não vai para checkpoint, chat ou print. O comando recusa `INSTALACAO_ATIVA` com a
   instalação ativa (e grava a recusa como `negado`), então **antes da pausa não há como
   rodá-lo**; na pausa, o `.env` ainda diz `Ativo` e o pedido de inatividade vai por `-e`:

   ```bash
   docker compose -p <appName> --env-file .env --profile operations run --rm \
     -e EstadoTenant=Inativo operations \
     acesso revisar --id-tenant <IdTenant> --id-ambiente <IdAmbiente>
   ```

   A cópia `pre-atualizacao` do passo 4, feita depois dele, é o ponto de recuperação (perda
   zero) e vale fazê-la mesmo que a `diaria` seja do mesmo dia: o `acesso revisar` e a atividade
   da interface gravam em `operacoes_acesso` e `sessoes_autenticacao` depois dela.
2. Passo 5 (migration) e passo 6 (Deploy) como acima, mas **mantenha `EstadoTenant=Inativo`**
   no Deploy do passo 6 até o passo 5 desta lista. Com a instalação inativa, o
   `/health/ready` responde **503** depois desse Deploy; o 200 só vale depois da reativação.
   O `VERSAO_IMAGEM=<tag-nova>` do passo 5 faz o `run` recriar o `postgres` já com a imagem
   nova (cerca de 6 s até ficar `healthy`), antes do Deploy.
3. **Comparação**: `acesso revisar` na versão nova. Esperado: a mesma contagem de contas, todas
   com `perfil` `usuario` e `perfilConhecido` `true`, sem o campo `permissoes`; situação
   (desativadas continuam desativadas) e senhas mantidas: as contas existentes entram com a
   senha que já tinham, sem troca obrigatória (`senhaProvisoria` `nenhuma`).
   **Conferência do passo 8 na L5**: aqui o `diff` **tem** diferenças esperadas, porque a
   migration muda dados e privilégios. Nos dados: `foundation.__EFMigrationsHistory` com uma
   migration a mais, a linha `access.permissoes_usuario` sai (a tabela deixa de existir) e
   `access.operacoes_acesso` ganha um registro por comando executado depois do retrato (cada
   `acesso revisar`, inclusive o recusado, `conta trocar-perfil` e `conta criar`) e
   `access.usuarios` ganha uma linha por conta criada (a de suporte). Nos privilégios (consulta do passo
   0), exatamente estas linhas (as concessões somem; o runtime passa a criar contas e a gravar o
   histórico):

   ```text
   < <BANCO_APP>_operador|access.permissoes_usuario|DELETE,INSERT,SELECT
   < <BANCO_APP>_runtime|access.permissoes_usuario|SELECT
   > <BANCO_APP>_runtime|access.operacoes_acesso|INSERT
   < <BANCO_APP>_runtime|access.usuarios|SELECT,UPDATE
   > <BANCO_APP>_runtime|access.usuarios|INSERT,SELECT,UPDATE
   ```

   Qualquer outra diferença: pare e registre antes de seguir (são os privilégios de um banco
   novo da L5, conferidos no ensaio).
4. **Administração**: promova a conta do administrador do cliente e crie a conta de suporte, se
   ainda não existir (§7):

   ```bash
   docker compose -p <appName> --env-file .env --profile operations run --rm operations \
     conta trocar-perfil --id-tenant <IdTenant> --id-ambiente <IdAmbiente> \
     --id-usuario <idUsuario> --perfil administrador
   ```

   Esperado: `"resultado":"sucesso"`. A troca de perfil encerra as sessões da conta.

   A conta de suporte não tem redefinição de senha pela interface (só bloquear, desbloquear e
   desativar). Se a senha provisória se perder, o caminho é a CLI, que também funciona com a
   instalação ativa: `conta redefinir-senha --id-tenant <IdTenant> --id-ambiente <IdAmbiente>
   --id-usuario <idUsuario>` (a senha é pedida sem eco, o comando vai **sozinho**, e a nova é
   provisória: o próximo login pede a troca). Guarde a senha no cofre **antes** de rodar.
5. **Reativação**: `EstadoTenant=Ativo` → **Save** → **Deploy**; `/health/ready` 200 e login do
   administrador mostrando “Meu acesso”.

Consulta do histórico das ações feitas pela interface (troca da própria senha, correção do
próprio nome), sem nome nem email na saída:

```bash
docker compose -p <appName> --env-file .env exec -T postgres psql -U postgres -d <BANCO_APP> -XtA -c "
  SELECT \"RegistradaEm\" || '|' || \"TipoOperacao\" || '|' || \"Resultado\" || '|' || coalesce(\"IdUsuarioAlvo\"::text, '-')
    FROM access.operacoes_acesso
   WHERE \"PapelExecutor\" = 'Usuario'
   ORDER BY \"RegistradaEm\" DESC LIMIT 20"
```

Recuperação: a mesma das seções abaixo (restauração da cópia `pre-atualizacao`). O `Down` da
migration não é caminho de recuperação.

### Recuperação (a): a migration falhou (passo 5)

A transação do EF desfaz tudo; o banco continua na versão anterior.

1. Religue a API antiga: `docker compose -p <appName> --env-file .env start api`.
2. Confira `/health/ready` 200 e o histórico de migrations inalterado:

   ```bash
   docker compose -p <appName> --env-file .env exec postgres \
     psql -U postgres -d <BANCO_APP> -c 'SELECT "MigrationId" FROM foundation."__EFMigrationsHistory" ORDER BY 1'
   ```

3. Registre a falha e a causa no checkpoint; corrija antes de tentar de novo.

### Recuperação (b): a versão nova falhou depois da migration (passo 6)

Sem migration reversa: volta-se a imagem anterior e restaura-se a cópia pré-atualização,
aceitando perder o que foi gravado depois dela.

1. Aba **Environment**: `VERSAO_IMAGEM=<tag-anterior>`, `EstadoTenant=Inativo` e a variável que
   causou a falha desfeita; as variáveis novas podem ficar (o Compose anterior as ignora). Aba
   **General**: Compose do commit anterior, se mudou → **Save** → **Deploy**; em seguida pare a API
   e remova o container de serviço que só existe na versão nova (o Deploy não o remove; na volta
   da v2 para a v1, o `agendador`):

   ```bash
   cd /etc/dokploy/compose/<appName>/code
   docker compose -p <appName> --env-file .env stop api
   docker rm -f <appName>-agendador-1
   docker ps -a --format '{{.Names}}\t{{.Image}}\t{{.Status}}' | grep <appName>
   ```

   Esperado: só `api` (parada) e `postgres` (healthy), ambos com a `<tag-anterior>`.
2. Restaure **substituindo** o banco da empresa pela cópia `pre-atualizacao`, seguindo
   [recuperacao.md §4](recuperacao.md#4-restaurar-uma-empresa) com `--substituir`.
3. Liberação: [recuperacao.md §5](recuperacao.md#5-liberação-depois-da-restauração) (inativa →
   `sessao revogar-todas` → `acesso revisar` → reativar).
4. Registre a perda (intervalo entre a cópia e a falha) e a causa no checkpoint. Com a cópia
   feita depois do passo 3 (API parada), a perda é zero.
5. Apague o banco anterior (`<BANCO_APP>_anterior_<UTC>`, recuperacao.md §4 passo 7) e, antes de
   tentar a atualização de novo, refaça o passo 0 (o retrato antigo já não vale) e o passo
   privilegiado (passo 2).
