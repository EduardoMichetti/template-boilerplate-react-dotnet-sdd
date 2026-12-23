# Adoção: criar o seu produto a partir deste repositório

Este guia diz como transformar o boilerplate no repositório do seu produto: o que criar, o que
renomear, o que manter como está e por onde seguir. Ele pressupõe que você já leu o
[README](../README.md) e, de preferência, rodou o [guia de execução local](execucao-local.md).

- [1. Criar o repositório](#1-criar-o-repositório)
- [2. Ajustar](#2-ajustar)
- [3. Manter](#3-manter)
- [4. Specs de exemplo](#4-specs-de-exemplo)
- [5. Primeiros passos](#5-primeiros-passos)

## 1. Criar o repositório

**Pelo modelo do GitHub (recomendado).** Na página do repositório, use **Use this template** →
**Create a new repository**. O resultado é um repositório seu, com os arquivos e sem o histórico
de commits e sem vínculo de fork com o original. O botão só aparece quando o repositório está
marcado como *Template repository*; se não aparecer, use a alternativa abaixo.

**Por clone, com novo remoto.** Serve para qualquer hospedagem Git e mantém o histórico do
original; para começar sem ele, apague a pasta `.git` e rode `git init -b main`.

```bash
git clone <url-do-repositório> <pasta-do-seu-produto>
cd <pasta-do-seu-produto>
git remote set-url origin <url-do-seu-repositório>
git push -u origin main
```

Depois de criar o repositório, habilite o GitHub Actions: os três fluxos de
[`.github/workflows/`](../.github/workflows/) rodam sozinhos no primeiro pull request para a
`main`.

## 2. Ajustar

Antes de editar, procure o nome atual com `git grep -n "boilerplate-react-dotnet-sdd"` e
`git grep -n "bps-"`: o resultado é a lista completa do que o seu repositório ainda traz do
original. A tabela abaixo diz onde fica cada item.

| Item | Onde fica | Observação |
| :--- | :--- | :--- |
| Nome do produto e `CodigoAplicacao` | [`infra/.env.example`](../infra/.env.example), [`infra/dokploy/.env.publicacao.example`](../infra/dokploy/.env.publicacao.example), [`backend/src/App.Api/Properties/launchSettings.json`](../backend/src/App.Api/Properties/launchSettings.json), valor padrão em [`AcessoTenantDbContextFactory.cs`](../backend/src/Platform.Infrastructure/Persistence/DesignTime/AcessoTenantDbContextFactory.cs), título do OpenAPI em [`TransformadorDocumentoOpenApi.cs`](../backend/src/App.Api/OpenApi/TransformadorDocumentoOpenApi.cs), título da [constituição](../.specify/memory/constitution.md) | `CodigoAplicacao` é uma variável obrigatória da instalação (1 a 100 caracteres) e entra na verificação do banco antes da migration e da subida da API. Os testes de contrato e de integração usam o mesmo valor: renomeie nos dois lados e rode a suíte. |
| Prefixo `bps-` das imagens (opcional) | [`backend-ci.yml`](../.github/workflows/backend-ci.yml), [`publicacao-imagens.yml`](../.github/workflows/publicacao-imagens.yml), [`infra/dokploy/compose.publicacao.yaml`](../infra/dokploy/compose.publicacao.yaml), scripts de [`infra/scripts/`](../infra/scripts/) | O prefixo é só um nome. Se trocar, troque nos três lugares ao mesmo tempo, senão o Compose de publicação procura uma imagem que o fluxo não publicou. |
| Prefixo `bps-` dos cookies (opcional) | [`ConfiguracaoAutenticacaoSessao.cs`](../backend/src/App.Api/Access/ConfiguracaoAutenticacaoSessao.cs) | Os nomes dos cookies aparecem no contrato OpenAPI e nos testes. É mudança de contrato HTTP: atualize `specs/001-fullstack-foundation/contracts/openapi.json` e regenere `frontend/src/api/contrato.gen.ts` com `npm run tipos:gerar` (veja a [referência técnica](referencia-tecnica.md)). Só vale a pena trocar se o prefixo atrapalhar. |
| Títulos e textos da interface | [`frontend/index.html`](../frontend/index.html) (título da aba) e [`frontend/src/app/shell/`](../frontend/src/app/shell/) (navegação e casca) | Os textos das telas ficam em [`frontend/src/screens/`](../frontend/src/screens/); os testes do frontend conferem esses textos. |
| Licença e autoria | [`LICENSE`](../LICENSE) | O boilerplate é MIT. Mantenha o aviso de copyright original e **acrescente** o seu em outra linha; não o substitua. |
| README | [`README.md`](../README.md) | Reescreva para o seu produto e mantenha só o que vale para ele. Detalhe técnico fica em `docs/`. |
| Valores dos exemplos de ambiente | [`infra/.env.example`](../infra/.env.example), [`infra/dokploy/.env.publicacao.example`](../infra/dokploy/.env.publicacao.example) | São exemplos sintéticos. Valores reais ficam só em arquivos privados (`.env*.local`, nunca versionados) e no seu cofre de senhas. |
| Segredos do GitHub | Configurações do repositório → Secrets and variables | Os fluxos incluídos usam só o `GITHUB_TOKEN` automático: nenhum segredo para criar. A publicação de imagens grava no registro do GitHub (GHCR) do dono do repositório e precisa de permissão de escrita em pacotes para o Actions, que o próprio fluxo declara. Num repositório que só deve validar o código, sem publicar, crie a variável `DESATIVAR_PUBLICACAO_IMAGENS` = `true` (aba Variables). Cópias, aviso de falhas e painel têm valores próprios, descritos nos [guias de operação](operacao/README.md). |
| Specs de exemplo | [`specs/`](../specs/) | Veja a seção 4. |

Depois de ajustar, rode os mesmos comandos do CI (lista em [Qualidade e CI](referencia-tecnica.md#qualidade-e-ci))
para confirmar que o repositório continua verde com o seu nome.

## 3. Manter

Estes itens são o que faz o repositório ser um boilerplate, e não apenas código. Mantenha-os, e
altere só com decisão registrada:

- **Constituição** ([`.specify/memory/constitution.md`](../.specify/memory/constitution.md)):
  as regras do projeto, que prevalecem sobre as demais instruções. Mude pelo
  `/speckit-constitution`, com a emenda descrita no pull request.
- **Instruções dos agentes**: [`.github/copilot-instructions.md`](../.github/copilot-instructions.md)
  (fonte única, importada pelo [`CLAUDE.md`](../CLAUDE.md)), as regras por caminho em
  [`.github/instructions/`](../.github/instructions/) e as skills. O [fluxo SDD](fluxo-sdd.md#3-onde-ficam)
  lista onde cada uma fica.
- **Gates de CI**: [`backend-ci.yml`](../.github/workflows/backend-ci.yml) e
  [`frontend-ci.yml`](../.github/workflows/frontend-ci.yml) (build, formatação, lint, tipos,
  testes, E2E com axe, auditoria de dependências e busca de segredos). Não afrouxe um gate para
  fazer uma mudança passar: corrija a mudança.
- **Orçamento do JavaScript inicial** ([`frontend/orcamento.json`](../frontend/orcamento.json)):
  verificado por `npm run orcamento`. Aumentar o limite é decisão consciente, não ajuste de CI.
- **ADRs** ([`docs/adr/`](adr/)): registram por que o desenho é assim. Quando a sua decisão
  divergir, escreva uma ADR nova em vez de reescrever a antiga.
- **Contratos versionados**: o OpenAPI do repositório e os tipos gerados do frontend mudam juntos.

## 4. Specs de exemplo

As specs [`001-fullstack-foundation`](../specs/001-fullstack-foundation/) e
[`002-administracao-contas-interface`](../specs/002-administracao-contas-interface/) são o
registro de como a própria base foi construída pelo fluxo. Você tem duas opções:

- **Manter como referência (recomendado no início).** Elas mostram, com casos reais, como é uma
  spec, um plano e uma lista de tarefas neste repositório; o [fluxo SDD](fluxo-sdd.md) aponta
  para elas em cada etapa. Os contratos de `specs/001-fullstack-foundation/contracts/` também
  são lidos por testes e pelo CI, então não apague essa pasta sem ajustar quem a usa.
- **Arquivar.** Quando o seu produto tiver as próprias specs, mova as duas para uma pasta de
  arquivo (por exemplo, `specs/arquivo/`) e atualize os links que apontam para elas; use
  `git grep -n "specs/001"` e `git grep -n "specs/002"` para achá-los. Registros históricos
  citam PRs e commits do repositório de origem, que não existem no seu.

As specs novas continuam a numeração em sequência (`003`, `004`…), conforme o Speckit.

## 5. Primeiros passos

1. **Rodar localmente.** Siga o [caminho principal](execucao-local.md#caminho-principal): do
   clone até entrar pela interface com a conta de administrador. Se algo falhar, veja os
   [problemas frequentes](execucao-local.md#problemas-frequentes).
2. **Ajustar o repositório ao seu produto.** Faça a seção 2 deste guia num pull request próprio,
   como ajuste técnico, sem spec.
3. **Escrever a primeira spec.** Funcionalidade de produto começa em `/speckit-specify`; o
   [fluxo SDD](fluxo-sdd.md) descreve cada etapa.
4. **Criar o primeiro módulo de negócio.** Siga o guia
   [Acrescentar um módulo de negócio](modularizacao.md#acrescentar-um-módulo-de-negócio); comece
   o módulo por uma spec.
5. **Publicar.** Leia a [visão geral de publicação](operacao/README.md): o que contratar, a ordem
   dos guias e o critério de "no ar".
