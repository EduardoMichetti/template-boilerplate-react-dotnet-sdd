# Arquitetura

Visão da arquitetura do boilerplate: o modelo de uma instalação e um banco por cliente e o mapa em
quatro visões (contexto, serviços de uma instalação, backend e frontend), cada uma com as ADRs que
a decidiram. O porquê de cada escolha, com custo e alternativas, está em
[Decisões de stack](decisoes-stack.md); a composição de módulos, em [Modularização](modularizacao.md).
A imagem do topo do README é um resumo deste mapa
([arquitetura-destaque.svg](assets/arquitetura-destaque.svg)); o detalhe está nas visões abaixo.

- [Resumo do modelo](#resumo-do-modelo)
- [Visão 1 — contexto](#visão-1--contexto)
- [Visão 2 — serviços de uma instalação](#visão-2--serviços-de-uma-instalação)
- [Visão 3 — camadas e módulos do backend](#visão-3--camadas-e-módulos-do-backend)
- [Visão 4 — frontend](#visão-4--frontend)
- [Regenerar a imagem de destaque](#regenerar-a-imagem-de-destaque)

O registro detalhado, com o desenho de cada incremento, fica em
[specs/001-fullstack-foundation/architecture.md](../specs/001-fullstack-foundation/architecture.md).

## Resumo do modelo

- **1 backend + 1 banco por instalação:** cada cliente roda na própria pilha de containers (Docker Compose local; um Compose por empresa no Dokploy, L4 — ver [Publicação: visão geral](operacao/README.md)).
- **Sem catálogo central:** não há banco compartilhado entre clientes nem listagem de tenants.
- **Marcador físico do banco:** o schema `foundation` guarda uma linha singleton com `IdTenant`/`IdAmbiente`. API, tooling de migrations e host operacional conferem o marcador e a versão do esquema antes de tocar em dados; divergência responde 503 `DEPENDENCY_UNAVAILABLE` (nunca 200 vazio ou 401 silencioso).
- **Projetos backend:** `Platform.Domain`, `Platform.Application`, `Platform.Infrastructure`, `Platform.Modules` (contrato de módulo e catálogo efetivo de permissões), `App.Composition` (lista única de módulos do produto), `App.Api` (HTTP) e `Platform.Operations` (console de operação, sem servidor HTTP).
- **Interface web:** React + TypeScript + Vite em [frontend/](../frontend/), compilada dentro da imagem da API e servida por ela na mesma origem (ver [Interface web](referencia-tecnica.md#interface-web) na referência técnica).

## Visão 1 — contexto

```mermaid
flowchart LR
    pessoasA["Pessoas da empresa A<br/>navegador"]
    pessoasB["Pessoas da empresa B<br/>navegador"]
    mantenedor["Mantenedor<br/>painel e SSH"]
    dns["DNS<br/>um domínio por empresa"]

    subgraph servidor["Servidor (VPS) com painel de publicação"]
        direction TB
        proxy["Proxy reverso<br/>HTTPS"]
        instA["Instalação da empresa A<br/>api, postgres, agendador"]
        instB["Instalação da empresa B<br/>api, postgres, agendador"]
        proxy --> instA
        proxy --> instB
    end

    ci["CI<br/>build e testes"]
    registro["Registro de imagens<br/>privado"]
    copias["Armazenamento de cópias<br/>um bucket por empresa"]
    aviso["Aviso de falhas"]

    pessoasA --> dns
    pessoasB --> dns
    dns --> proxy
    mantenedor --> servidor
    ci -- "publica imagens" --> registro
    registro -. "imagens por tag" .-> servidor
    instA -. "cópias" .-> copias
    instB -. "cópias" .-> copias
    servidor -. "falhas de cópia e de limpeza" .-> aviso
```

Cada empresa tem a própria instalação, com banco exclusivo e domínio próprio; não existe catálogo
central nem backend compartilhado ([ADR 0001](adr/0001-single-tenant-per-deploy.md)). Várias
instalações podem dividir um servidor, mas cada uma é um projeto Compose isolado, publicado a partir
de imagens prontas do registro, nunca compilado no servidor
([ADR 0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md)). As cópias saem do servidor para um
armazenamento externo, uma área por empresa. Na homologação, os serviços são Dokploy (painel e
Traefik), GHCR, Cloudflare R2 e Telegram; ver [Publicação: visão geral](operacao/README.md).

## Visão 2 — serviços de uma instalação

```mermaid
flowchart LR
    navegador["Navegador"]
    operador["Operador<br/>login individual"]

    subgraph instalacao["Instalação de uma empresa (um projeto Compose)"]
        direction LR
        api["api<br/>API HTTP + interface web"]
        agendador["agendador<br/>sessao limpar, semanal"]
        migrations["migrations<br/>perfil pontual"]
        operations["operations<br/>perfil pontual"]
        postgres[("postgres<br/>banco exclusivo")]

        api -- "banco_runtime" --> postgres
        agendador -- "login do grupo banco_agendador" --> postgres
        migrations -- "banco_owner" --> postgres
        operations -- "login do grupo banco_operador" --> postgres
    end

    navegador -- "HTTPS, mesma origem" --> api
    operador -- "docker compose run" --> operations
```

`api` e `postgres` ficam sempre no ar; a `api` serve a interface e a API na mesma origem
([ADR 0004](adr/0004-interface-servida-pela-api.md)). `migrations` e `operations` sobem só por perfil,
sob demanda: o runtime não tem DDL e as contas também são mantidas pelo host operacional
([ADR 0002](adr/0002-sessoes-e-operacao-acesso-local.md)). O `agendador` existe só no Compose de
publicação ([infra/dokploy/compose.publicacao.yaml](../infra/dokploy/compose.publicacao.yaml)); o
Compose local ([infra/compose.yaml](../infra/compose.yaml)) tem os outros quatro
([ADR 0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md)). Cada seta usa uma identidade própria
do banco (`banco` é o nome do banco da instalação); o que cada uma pode está em
[Identidades do PostgreSQL por instalação](referencia-tecnica.md#identidades-do-postgresql-por-instalação).

## Visão 3 — camadas e módulos do backend

```mermaid
flowchart TB
    api["App.Api<br/>endpoints, Problem Details, OpenAPI"]
    operations["Platform.Operations<br/>CLI de operação"]
    composition["App.Composition<br/>lista única de módulos"]
    infrastructure["Platform.Infrastructure<br/>EF Core, Identity, persistência"]
    modules["Platform.Modules<br/>IModulo, declaração, catálogo"]
    modulo["NomeDoModulo<br/>implementação do módulo de negócio"]
    contratos["NomeDoModulo.Contracts<br/>declaração e contratos públicos"]

    subgraph application["Platform.Application"]
        direction TB
        casosUso["casos de uso, portas, DTOs"]
        validation["base: Validation"]
    end

    subgraph domain["Platform.Domain"]
        direction TB
        regras["regras e catálogos de erro"]
        base["base: Results, Time, Identifiers"]
    end

    api --> composition
    api --> infrastructure
    api --> application
    operations --> composition
    operations --> infrastructure
    operations --> application
    composition --> modules
    composition -.-> modulo
    modulo --> modules
    modulo --> contratos
    contratos --> modules
    infrastructure --> application
    modules --> application
    modules --> domain
    application --> domain
```

As setas são referências de projeto e apontam para o domínio; o grafo não tem ciclos e é verificado
por testes de arquitetura ([LayerDependencyTests](../backend/tests/Platform.UnitTests/Architecture/LayerDependencyTests.cs),
[TestesArquiteturaModulos](../backend/tests/Platform.UnitTests/Architecture/TestesArquiteturaModulos.cs)).
Módulos entram em compilação pela lista única de `App.Composition`; a seta tracejada é a referência
que cada produto acrescenta ([ADR 0005](adr/0005-composicao-de-modulos.md)). A base compartilhada é
uma lista fechada de namespaces dentro de `Platform.Domain` e `Platform.Application`, sem dependência
de outro `Platform.*` ou `App.*` ([ADR 0009](adr/0009-base-compartilhada-fundacao-e-modulos.md)).
Este repositório não tem módulo de negócio; o exemplo é o módulo sintético de teste
([Modularização](modularizacao.md)).

## Visão 4 — frontend

```mermaid
flowchart TB
    main["main.tsx"]
    app["src/app<br/>rotas e casca"]
    session["src/session<br/>provedor de sessão e tema"]
    update["src/update<br/>aviso de nova versão"]
    screens["src/screens<br/>telas da fundação"]
    components["src/components<br/>componentes da fundação"]
    apiCliente["src/api<br/>ClienteApi e consultas"]
    modulosFuturos["src/modules<br/>com o primeiro módulo real"]

    subgraph base["Base compartilhada"]
        direction LR
        ui["src/components/ui<br/>kit visual"]
        icons["src/components/icons"]
    end

    main --> app
    app --> session
    app --> screens
    app --> components
    app --> apiCliente
    app --> base
    app -.-> modulosFuturos
    session --> apiCliente
    session --> update
    screens --> session
    screens --> components
    screens --> apiCliente
    screens --> base
    components --> apiCliente
    components --> base
    modulosFuturos -.-> base
    modulosFuturos -.-> apiCliente
```

`src/app` define as rotas e a casca autenticada, dentro da qual ficam todas as telas com sessão
([ADR 0007](adr/0007-casca-autenticada-e-modulos-no-frontend.md)). `ClienteApi`, em `src/api`, é o
único transporte HTTP; as consultas usam TanStack Query sobre ele
([ADR 0006](adr/0006-stack-de-crescimento-do-frontend.md)), e a interface compilada é servida pela
própria API ([ADR 0004](adr/0004-interface-servida-pela-api.md)). `ui` e `icons` são a base
compartilhada: não importam API, sessão, telas nem módulos, regra verificada por lint e por teste
([ADR 0009](adr/0009-base-compartilhada-fundacao-e-modulos.md)). `src/modules` e a lista
`src/app/composicao.ts` ainda não existem: entram com o primeiro módulo de negócio real (tracejado).

## Regenerar a imagem de destaque

A imagem do topo do README, [docs/assets/arquitetura-destaque.svg](assets/arquitetura-destaque.svg),
é gerada a partir da fonte textual [docs/assets/arquitetura-destaque.mmd](assets/arquitetura-destaque.mmd).
A fonte é a referência: se as duas divergirem, vale o `.mmd`, e o `.svg` deve ser regenerado.

Depois de alterar o `.mmd`, rode na raiz do repositório:

```bash
npx -y @mermaid-js/mermaid-cli@12.2.0 -i docs/assets/arquitetura-destaque.mmd -o docs/assets/arquitetura-destaque.svg -b white
```

- O `npx` baixa a ferramenta só para esse comando, sem alterar `package.json` nem lockfiles; a versão
  fica fixada no comando. Para usar outra, troque o número aqui no mesmo conjunto de alterações.
- O fundo branco (`-b white`) mantém a imagem legível no tema escuro do GitHub.
- Altere o `.mmd` e o `.svg` no mesmo conjunto de alterações e confira a imagem antes de enviar.
- As quatro visões acima não geram imagem: o GitHub desenha os blocos `mermaid` direto do texto.
