# Referência técnica

Detalhe técnico da instalação e da interface: identidades do banco, variáveis, host operacional, comportamento da interface web, sessão, dados pessoais e CI. Para rodar a aplicação, veja a [execução local](execucao-local.md); para o desenho geral, a [arquitetura](arquitetura.md).

- [Identidades do PostgreSQL por instalação](#identidades-do-postgresql-por-instalação)
- [Variáveis da instalação](#variáveis-da-instalação)
- [Host operacional](#host-operacional)
- [Interface web](#interface-web)
- [Interface web — contas, minha conta e tema](#interface-web--contas-minha-conta-e-tema)
- [Sessão, HTTPS e chaves](#sessão-https-e-chaves)
- [Dados pessoais](#dados-pessoais)
- [Qualidade e CI](#qualidade-e-ci)

## Identidades do PostgreSQL por instalação

As roles derivam do nome do banco da instalação (`BANCO_APP`) e são criadas por [infra/docker/init-db.sh](../infra/docker/init-db.sh) na criação do volume. Os GRANTs por tabela são emitidos pelas migrations (a inicial, a incremental `PermissoesAgendadorSessoes` da v2 para o agendador e a `PerfisAdministracaoContas` da L5, que dá ao runtime a criação de contas e o registro das ações feitas pela interface e remove a tabela de concessões).

| Role | Quem usa | Pode | Não pode |
| :--- | :--- | :--- | :--- |
| `<banco>_owner` | Somente o serviço `migrations` | DDL e grants do banco em janela de manutenção | Ser montada na API ou usada no dia a dia |
| `<banco>_runtime` | Somente a API | Ler marcador, SELECT/INSERT/UPDATE de contas (Identity, lockout e administração pela interface, L5), SELECT/INSERT/UPDATE de sessões e INSERT no histórico de operações (autor `Usuario`) | DDL, DELETE de contas ou sessões, alterar marcador, UPDATE/DELETE do histórico |
| `<banco>_operador` (grupo NOLOGIN) | Logins individuais de operador | DML de contas/sessões e INSERT de auditoria | DDL, UPDATE/DELETE de auditoria, outro banco |
| `<banco>_agendador` (grupo NOLOGIN, v2) | Login do agendador (`LOGIN_AGENDADOR`), só no serviço `agendador` | `sessao limpar`: ler marcador e histórico de migrations, SELECT/DELETE de sessões, INSERT de auditoria com `PapelExecutor=Agendador` | Qualquer outro comando (`AUTORIZACAO_NEGADA`, sem registro), ler contas, DDL |

Em banco já publicado, o grupo e o login do agendador são criados pelo passo privilegiado `bps-preparar-agendador.sh` **antes** da migration v2 (a migration não tem `CREATEROLE` e falha citando o grupo ausente); ver [operations §10](../specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador).

Cada operador tem **login PostgreSQL individual** (`LOGIN_OPERADOR_ACESSO`, ex.: `appdb_cliente_a_op_maria`), membro de `<banco>_operador`, com senha própria. O host operacional confere `session_user`, a igualdade com `OperacaoAcesso__LoginAutorizado` e a pertença ao grupo; nome informado em argumento nunca substitui essa identidade. Detalhes em [operations.md §3](../specs/001-fullstack-foundation/contracts/operations.md#3-identidades-técnicas-e-pré-requisitos-l2).

## Variáveis da instalação

Variáveis do arquivo privado de cada instalação (`infra/.env.local`, `infra/.env.b.local`). Como criar os arquivos: [duas instalações (A e B)](execucao-local.md#duas-instalações-a-e-b).

| Variável | Uso |
| :--- | :--- |
| `CodigoAplicacao`, `IdAmbiente`, `IdTenant`, `NomeExibicaoTenant`, `EstadoTenant` | Identidade da instalação (não secretos). `EstadoTenant=Inativo` em manutenção, `Ativo` para atender. |
| `PORTA_API` | Porta da API no loopback do host (A e B distintas). |
| `BANCO_APP` | Banco exclusivo da instalação; nomes das roles derivam dele. |
| `SENHA_SUPERUSUARIO_POSTGRES` | Somente o serviço `postgres`. |
| `SENHA_OWNER` | Somente o serviço `migrations`. |
| `SENHA_RUNTIME` | Somente a `api`. |
| `LOGIN_OPERADOR_ACESSO`, `SENHA_OPERADOR_ACESSO` | Somente o serviço `operations` (login individual). |
| `LOGIN_AGENDADOR`, `SENHA_AGENDADOR` | Login do agendador (v2): o `init-db.sh` cria o grupo `<BANCO_APP>_agendador` e este login; sem eles a migration v2 falha. Banco local anterior à v2: recrie o volume ([como recriar o banco](execucao-local.md#recriar-o-banco-local-do-zero)). |
| `Sessao__InatividadeMinutos` | Opcional. Janela de inatividade da sessão, inteiro **5–240**, padrão **30**; não pode ser maior que o teto. Vazio = padrão; fora da faixa ou não inteiro impede a API de iniciar. |
| `Sessao__TetoAbsolutoMinutos` | Opcional. Teto absoluto da sessão desde o login, inteiro **30–720**, padrão **600**. Vazio = padrão; fora da faixa ou não inteiro impede a API de iniciar. |
| `Sessao__PrazoAbsolutoMinutos` | **Obsoleta (L2.1).** Não defina: com valor, a API não inicia e o diagnóstico indica as duas chaves acima. |
| `OperacaoAcesso__RetencaoSessoesDias` | Opcional. Retenção do `sessao limpar`, inteiro **1–365**, padrão **30**. |
| `Migracoes__PermitirInicializarBancoVazio` | Somente tooling: `true` apenas na primeira inicialização de banco vazio aprovado. |
| `PORTA_POSTGRES_DEPURACAO` | Somente com `infra/compose.depuracao.yaml` (PostgreSQL publicado no loopback). |

Cada serviço recebe **somente a própria credencial**; a API nunca recebe senha de owner nem de operador.

## Host operacional

Os exemplos usam a variável `$compose` (`infra/compose.yaml`), definida na [execução local](execucao-local.md).

Desde a L5 o dia a dia das contas é feito pela interface (tela **Contas**, só para o perfil `administrador`). O host operacional `Platform.Operations`, publicado apenas no perfil pontual `operations`, prepara a empresa (administrador do cliente e conta de suporte), é o caminho de recuperação (criar ou promover um administrador) e pode tudo sobre a conta de suporte:

```powershell
$op = "docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local --profile operations run --rm operations"
```

| Comando | Efeito |
| :--- | :--- |
| `conta criar --id-tenant UUID --id-ambiente UUID --email EMAIL --nome-exibicao NOME --perfil CODIGO [--suporte]` | Cria conta local com perfil (`administrador` ou `usuario`); `--suporte` só com `administrador`. A senha, lida por prompt sem eco ou, com a entrada padrão redirecionada, por duas linhas dela (G32), é **provisória** (7 dias): a pessoa troca no primeiro acesso. |
| `conta trocar-perfil --id-tenant UUID --id-ambiente UUID --id-usuario UUID --perfil CODIGO` | Troca o perfil e encerra as sessões; recusa deixar a empresa sem administrador ativo (`ULTIMO_ADMINISTRADOR`). |
| `conta desativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID [--motivo MOTIVO]` | Desativa e revoga todas as sessões; `MOTIVO` ∈ `desligamento`, `afastamento`, `suspeita-uso-indevido`, `outro`. |
| `conta reativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Reativa com uma **senha provisória nova** (a anterior deixa de valer), sem ressuscitar sessões; bloqueio administrativo anterior continua. |
| `conta desbloquear --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Limpa o bloqueio administrativo e o temporário. |
| `conta redefinir-senha --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Redefine a senha como provisória (prompt sem eco), remove lockout e revoga sessões. |
| `conta revogar-sessoes --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Revoga todas as sessões da conta. |
| `sessao limpar --id-tenant UUID --id-ambiente UUID` | Remove sessões encerradas há mais que `OperacaoAcesso__RetencaoSessoesDias` (padrão 30), contados da expiração efetiva (inatividade ou teto, o que ocorrer primeiro) ou da revogação; sessão ativa nunca é removida. |

Exemplo: `Invoke-Expression "$op conta criar --id-tenant <IdTenant> --id-ambiente <IdAmbiente> --email acesso@example.invalid --nome-exibicao 'Teste A' --perfil administrador"`.

- Senhas **nunca** vão em argumento, variável de ambiente, stdout ou arquivo; argumentos como `--senha`/`--actor` são rejeitados. Para automação (G32), envie senha e confirmação por pipe com `run --rm -T operations ...`, gerando a senha em memória e sem imprimi-la — como faz o roteiro dos E2E.
- **Perfis (L5):** as permissões vêm só do perfil. `administrador` tem o catálogo efetivo inteiro (fundação + módulos); `usuario` tem `foundation.context.read` e o que cada módulo declarar para ele. `permissao conceder`/`revogar` foram **substituídos**: falham com `COMANDO_SUBSTITUIDO` ("use conta trocar-perfil"), sem tocar no banco.
- **Conta de suporte:** uma por empresa (`--suporte`), para o mantenedor; pela interface só pode ser bloqueada, desbloqueada ou desativada.
- Saída: um objeto JSON em stdout (`idOperacao`, `resultado` `sucesso`/`negado`/`falha`, `codigo`…); exit code 0 somente para sucesso persistido e auditado. Toda execução com alvo validado grava um `RegistroOperacaoAcesso` com o login individual do operador.
- **`sessao limpar` não roda dentro da API:** a API não tem job, timer nem `IHostedService` de limpeza. Localmente, execute manualmente; publicado, um Schedule Job semanal do Dokploy executa o comando no serviço `agendador` com o login do agendador e avisa falhas no Telegram ([publicacao.md §9](operacao/publicacao.md#limpeza-semanal-de-sessões-a-partir-da-v2)).
- **Comandos de liberação após restauração (L4):** `sessao revogar-todas` e `acesso revisar` ([operations §10](../specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador), [recuperacao.md §5](operacao/recuperacao.md#5-liberação-depois-da-restauração)).

Contrato completo em [operations.md §5](../specs/001-fullstack-foundation/contracts/operations.md#5-host-operacional-l2--fr-033).

## Interface web

Comportamento observável em [contracts/ui.md](../specs/001-fullstack-foundation/contracts/ui.md); decisões nas ADRs [0004](adr/0004-interface-servida-pela-api.md), [0006](adr/0006-stack-de-crescimento-do-frontend.md) e [0007](adr/0007-casca-autenticada-e-modulos-no-frontend.md).

- **Servida pela API, na mesma origem.** O `Dockerfile.api` compila o frontend num estágio Node e copia `dist/` para o web root da API. Sem CORS, sem build por ambiente e sem configuração embutida no bundle: a empresa vem de `GET /api/v1/tenant` (público, sem `X-Tenant-Id`) e as chamadas autenticadas usam o mesmo cookie de sessão.
- **Cabeçalhos:** toda página e resposta leva `Content-Security-Policy` sem `unsafe-inline` (`default-src 'self'; script-src 'self'; style-src 'self'; … frame-ancestors 'none'`); nada de estilo ou script inline (prop `style` proibida pelo lint). `index.html`, rotas da interface, `/api`, `/openapi` e `/health` respondem `Cache-Control: no-store`; só `/assets/*` (nomes com hash de conteúdo) é `public, max-age=31536000, immutable`. Rotas desconhecidas sob `/api`, `/openapi`, `/health` e `/assets` são 404 — nunca devolvem o `index.html`.
- **Nova versão:** o build grava um `buildId` (hash de conteúdo) que a API anuncia em `/api/v1/tenant`; diferença do embutido mostra "Nova versão disponível". Falha ao carregar um arquivo da interface recarrega a página **uma** vez (sem marcador gravado). Fora de Development/Testes, a API não inicia sem o build da interface no web root.
- **Navegadores:** duas últimas versões estáveis de Chrome, Edge e Firefox desktop. Cookies não são isolados por porta: use **um perfil de navegador por instalação** (ex.: A em `http://localhost:8080`, B em outro perfil).
- **Nada no navegador:** conta, contexto, empresa e estado da tela vivem só na memória da aba. Nada em `localStorage`, `sessionStorage`, IndexedDB ou cookie legível por script (o lint bloqueia o uso e os E2E verificam ao fim de cada jornada). Sem telemetria; nenhuma requisição sai da origem.
- **Nova entrada no próprio local:** quando a sessão expira ou é revogada, a casca inteira fica escondida e inerte e um diálogo pede nova entrada. Com a **mesma conta**, a tela volta exatamente como estava e só leituras (`GET`) são repetidas; gravações negadas **não** são reenviadas ("A ação não foi concluída. Repita após entrar."). Com outra conta, todo o estado é descartado. Sem login silencioso, temporizador de expiração ou keep-alive.
- **Várias abas:** `BroadcastChannel('bps-sessao')` leva apenas `{ "tipo": "logout" }` após um logout explícito. Expiração e revogação são percebidas por cada aba na próxima chamada ou ao voltar o foco, visibilidade ou navegação (revalidação de `/me`, uma por vez, sem polling).
- **Casca autenticada:** cabeçalho (empresa, usuário, **Sair**), navegação "Principal" com "Meu acesso" e `<main>`, com "Pular para o conteúdo" como primeiro Tab. Navegação em três faixas: ≥ 1024 px lateral expandida, 768–1023 px trilho com ícones e "Expandir menu", < 768 px botão "Menu" no cabeçalho abrindo um painel. Fora da casca: carregando, indisponível, entrada e página não encontrada sem sessão.
- **Dados da API:** `ClienteApi` (fetch na mesma origem, antiforgery antes de login/logout, categorias de erro de ui.md §3) e TanStack Query por cima dele, **sem** retry, refetch no foco/reconexão/intervalo ou persistência; a revalidação é controlada pela sessão. Chaves pelo guia de consultas da L5 (fábricas `chaves*` começando pelo dono do módulo, `['foundation', 'accounts', …]`; [ADR 0006, revisão L5](adr/0006-stack-de-crescimento-do-frontend.md#revisão-l5-2026-12)).
- **Tipos do contrato gerados (L5):** `npm run tipos:gerar` gera [frontend/src/api/contrato.gen.ts](../frontend/src/api/contrato.gen.ts) a partir do `openapi.json` promovido, por script próprio ([frontend/scripts/gerar-tipos-contrato.mjs](../frontend/scripts/gerar-tipos-contrato.mjs), sem dependência); [tipos.ts](../frontend/src/api/tipos.ts) só reexporta e dá apelidos. `npm run tipos:verificar` (no CI) falha se o arquivo gerado não corresponde ao contrato: ao mudar o OpenAPI, regenere no mesmo PR.

## Interface web — contas, minha conta e tema

Administração de contas, minha conta e tema (L5).

Comportamento em [ui.md da 002](../specs/002-administracao-contas-interface/contracts/ui.md).

- **Perfis:** `administrador` vê "Meu acesso" e **Contas**; `usuario` vê só "Meu acesso". A interface não decide regra: as ações oferecidas vêm de `availableActions` do detalhe e os perfis de `assignable` (`GET /api/v1/profiles`).
- **Contas** (`/contas`): lista com busca (aplicada enquanto se digita, a partir de 1 caractere, ou na hora por Enter/"Buscar"), filtros (situação, perfil, último acesso), ordem e página **no endereço** (voltar e recarregar mantêm); tabela a partir de 1024 px e cartões abaixo. **Nova conta** (`/contas/nova`) com senha provisória. **Ações** na própria linha da lista ou no **detalhe** (`/contas/:id`), num diálogo (tela cheia abaixo de 768 px), sem trocar de tela: bloquear (com motivo), desbloquear, trocar perfil, redefinir senha, encerrar sessões, desativar (com motivo), reativar (com senha provisória nova) e corrigir nome/e-mail enquanto a pessoa não entrou. Toda ação confirma e cria um registro no histórico com o autor. A própria conta não tem ações (use **Minha conta**) e a conta de suporte só aceita bloquear, desbloquear e desativar; a empresa nunca fica sem administrador ativo.
- **Senha provisória:** toda senha definida por outra pessoa (criação, redefinição, reativação, CLI) vale 7 dias e só serve para trocá-la: depois de entrar, a pessoa cai em `/trocar-senha` e o resto da API responde 403 `PASSWORD_CHANGE_REQUIRED` até a troca; vencida, o login responde `AUTH_PASSWORD_EXPIRED`.
- **Minha conta** (`/minha-conta`, pelo nome no cabeçalho): corrigir o próprio nome e trocar a senha em `/minha-conta/senha` (a sessão atual continua com cookie novo; as outras são encerradas).
- **Tema:** seletor Sistema/Claro/Escuro na casca, salvo no servidor (`PUT /api/v1/me/theme`) e aplicado antes do primeiro quadro autenticado; a tela de entrada segue o sistema. Falha ao salvar volta ao tema anterior com aviso.
- **Kit visual e pastas:** componentes visuais em `src/components/ui` (base compartilhada, [ADR 0009](adr/0009-base-compartilhada-fundacao-e-modulos.md): não chamam API nem sessão, o lint e um teste de importações conferem); telas em `src/screens/accounts` e `src/screens/settings`; no backend, `Accounts` em `App.Api`, `Platform.Application/Access` e `Platform.Infrastructure/Access`. Formulários com TanStack Form + Zod (`import * as z from 'zod'`); avisos com Base UI (`@base-ui/react/toast`; `select` e `scroll-area` proibidos por injetarem `<style>`); ações da conta num diálogo modal `<dialog>` nativo (`Dialogo` do kit), feitas na própria lista ou no detalhe. Telas de contas e de minha conta carregam sob demanda.

## Sessão, HTTPS e chaves

- **Modo local = Development + loopback.** O Compose roda a API com `ASPNETCORE_ENVIRONMENT=Development` e publica a porta só em `127.0.0.1`. Nesse modo, os cookies são `bps-session`/`bps-csrf` e aceitam HTTP. Não publique esse modo para acesso remoto.
- **Fora de Development, HTTPS é obrigatório:** cookies `__Host-bps-session`/`__Host-bps-csrf` com `Secure`, `HttpOnly`, `SameSite`, `Path=/` e sem `Domain`; use um host por instalação.
- **Sessão (L2.1):** expira por **inatividade** (`Sessao__InatividadeMinutos`, 5–240, padrão 30) ou pelo **teto absoluto** desde o login (`Sessao__TetoAbsolutoMinutos`, 30–720, padrão 600), o que ocorrer primeiro. Janela e teto são **fixados na emissão**: mudar a configuração só afeta sessões novas.
  - Só requisições autenticadas **aceitas** (`/me`, `/context` depois de instalação ativa e permissão) renovam a inatividade; respostas negadas (401/403/409, `CSRF_INVALID`), login, logout, antiforgery, health e OpenAPI não renovam. O uso **nunca** estende o teto.
  - O registro de uso grava no máximo **1 vez por minuto** por sessão, então a inatividade pode expirar até **60 s antes** do nominal (tolerância a favor da segurança). Não há `Set-Cookie` em `/me`/`/context`.
  - Login devolve `expiresAt` (teto) e `idleTimeoutMinutes`; `/me` devolve `sessionExpiresAt` (teto) e `sessionIdleTimeoutMinutes`. O instante de expiração por inatividade não é exposto.
  - Sem remember-me, refresh token nem renovação por login silencioso. Logout revoga no banco antes do 204.
  - Toda sessão negada responde o mesmo 401 `AUTH_REQUIRED`; o **motivo** (`Inatividade`, `TetoAbsoluto`, `Revogada`, `Invalida`, `Ausente`) vai **só para o log**, no evento `EventId 1002 SessaoNegada` (`Information`), com `TraceId` e `IdOperacao`, sem cookie, ids de sessão/conta, email ou IP.
  - A chave obsoleta `Sessao__PrazoAbsolutoMinutos` com valor impede a inicialização.
- **Key ring por instalação:** `ProtecaoDados__DiretorioChaves` aponta para um volume privado da instalação (`chaves_protecao_dados` no Compose). O discriminador do Data Protection combina `CodigoAplicacao/IdAmbiente/IdTenant`. Perder o volume invalida as sessões em curso.
- **Certificado em produção:** fora de Development, `ProtecaoDados__ArquivoCertificado` (PFX com chave privada) é obrigatório e `ProtecaoDados__ArquivoSenhaCertificado` aponta para um arquivo com a senha. Monte ambos como arquivos privados; nunca em Git, imagem ou build argument.
- **Proxies:** localmente `X-Forwarded-*` não é processado (`CabecalhosEncaminhados:ProxiesConfiaveis` vazio). Publicado (L4), a lista recebe a sub-rede da rede isolada da empresa (`REDE_PROXY_CIDR`), por onde entra o Traefik; sem ela o limite de login fica global e a interface falha no antiforgery ([publicacao.md §8](operacao/publicacao.md#8-domínio-com-https-reativação-e-rede-do-proxy)).
- **Fora de Development (L4):** `Strict-Transport-Security: max-age=31536000` e, com `Publicacao__NaoIndexar=true` (homologação), `X-Robots-Tag: noindex, nofollow`.

Detalhes em [ADR 0002](adr/0002-sessoes-e-operacao-acesso-local.md) e [operations.md §4](../specs/001-fullstack-foundation/contracts/operations.md#4-contrato-http-l2).

## Dados pessoais

A fundação armazena somente dois campos pessoais por conta (Constituição VI):

| Campo | Onde fica |
| :--- | :--- |
| `Email` | Tabela de usuários no banco **da própria instalação** (schema `access`). |
| `NomeExibicao` | Mesma tabela, no mesmo banco. |

- Não há cópia em banco central nem em outra instalação.
- Email, nome, senha, hash, cookie, ticket de sessão e string de conexão **nunca** aparecem em logs, respostas de erro (Problem Details) ou saída do host operacional. A saída do host traz só identificadores (`idUsuario`, `idOperacao`) e o login técnico do operador.
- `/api/v1/me` devolve email e nome apenas da própria conta autenticada; a lista e o detalhe de contas (L5) só para quem tem `foundation.accounts.read` (perfil `administrador`). A busca por nome ou e-mail vai na query string, por isso o log de hospedagem do ASP.NET Core fica em `Warning` (não registra URLs).
- O tema escolhido e o último acesso ficam na tabela de contas da própria instalação; o histórico de ações (`access.operacoes_acesso`) guarda nome e e-mail anterior e novo só nas correções de dados.
- Senhas são armazenadas só como hash do ASP.NET Core Identity.
- **Retenção e base legal** dos dados pessoais são definidas pelo **produto derivado**; a fundação oferece apenas a retenção técnica de sessões encerradas (`sessao limpar`).

## Qualidade e CI

[.github/workflows/backend-ci.yml](../.github/workflows/backend-ci.yml) roda em alterações de `backend/**`, `infra/**` e arquivos de build:

- restore `--locked-mode`, build, `dotnet format --verify-no-changes` e testes (`--minimum-expected-tests 1`, nenhuma execução sem testes aprova);
- validação de `infra/compose.yaml` com valores fictícios gerados na execução, e confirmação de que `infra/.env.example` sozinho falha;
- auditoria NuGet bloqueando vulnerabilidades altas/críticas;
- Gitleaks contra secrets. Falso-positivo só é aceito após triagem, por fingerprint exato em [.gitleaksignore](../.gitleaksignore) (nunca por regra ou caminho inteiro).
- build das imagens `api` e `operations` e verificação de distribuição do SC-004 ([verificar-sc004.sh](../infra/scripts/verificar-sc004.sh));
- L4: build das quatro imagens publicáveis, [verificar-restauracao.sh](../infra/scripts/verificar-restauracao.sh) e conferência do Compose de publicação (serviços esperados, só `image:`, sem portas nem bind mount, cada serviço só com a própria credencial; o exemplo sozinho falha).

[.github/workflows/frontend-ci.yml](../.github/workflows/frontend-ci.yml) roda em alterações de `frontend/**`, `backend/**` e `infra/**`, com `HUSKY=0`:

- job **qualidade**: `npm ci`, formatação, lint, tipos, Vitest, build, orçamento, `npm audit --audit-level=high`, nomes de pasta e Gitleaks sobre `frontend/` e `frontend/dist`;
- job **e2e**: roteiro da stack, Chromium do Playwright, E2E, duração total no resumo do job (falha acima de 45 min, SC-001), relatório e traces como artefato em falha e `-Encerrar` ao fim.

Ambos os workflows disparam em pull request para `main` e, no push para `main`, são chamados por `publicacao-imagens.yml`; ações fixadas por SHA e `permissions: contents: read`.

[.github/workflows/publicacao-imagens.yml](../.github/workflows/publicacao-imagens.yml) roda no push para `main` (alterações de `backend/**`, `frontend/**`, `infra/**`, workflows e arquivos de build): chama os dois CIs e, só com ambos verdes, publica as quatro imagens no GHCR (`packages: write` apenas nesse job). A variável de repositório `DESATIVAR_PUBLICACAO_IMAGENS` = `true` desliga só a publicação, mantendo os CIs; é como o modelo público roda, sem acesso de escrita aos pacotes do dono. Mudanças só em `docs/**` ou `specs/**` não disparam nenhum workflow e não geram imagem nova.

Pull requests seguem [.github/pull_request_template.md](../.github/pull_request_template.md) (objetivo, riscos, evidências, documentação, contratos, tenants, dependências e critérios de qualidade).

### Orçamento do JavaScript inicial

**NFR-013.** o JavaScript do carregamento inicial (entrada e seus imports estáticos) deve somar no máximo `limiteBytesGzip` de [frontend/orcamento.json](../frontend/orcamento.json) (204 800 = 200 KiB gzip); código carregado sob demanda não conta. Um produto derivado **pode** ajustar o limite, no mesmo PR, com justificativa documentada (o que entrou, por que não pode ser carregado sob demanda e o novo valor) na descrição do PR e numa ADR do produto.
