# Implementation Plan: Documentação de entrada e preparação da publicação aberta

**Branch**: `003-documentacao-publicacao` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/003-documentacao-publicacao/spec.md`

## Summary

Reorganizar a documentação para quem chega ao repositório e preparar a cópia aberta sem
histórico. O README vira uma porta de entrada curta (o que é, stack, imagem da arquitetura, o que vem
pronto, engenharia e qualidade, o que não vem, trilha de adoção, mapa da documentação). O detalhe técnico que hoje ocupa
o README (389 linhas) vai, sem perda, para guias em `docs/`. Entram documentos novos: execução
local, arquitetura em Mermaid com imagem de destaque gerada dela, decisões de stack com custo e
benefício, modularização com guia de módulo, adoção pelo repositório modelo, fluxo SDD, visão
geral de publicação, política de segurança e o roteiro da cópia aberta com checklist verificável.
Nenhum código, contrato HTTP ou workflow muda; a validação é de leitura, links, existência dos
comandos citados, varredura de segredos e busca de valores reais de homologação
([research](research.md), [estrutura](contracts/estrutura-documentacao.md),
[checklist](contracts/checklist-pre-publicacao.md)).

## Technical Context

**Language/Version**: Markdown (GitHub Flavored Markdown) com diagramas Mermaid desenhados pelo
GitHub; uma imagem SVG gerada a partir de um diagrama Mermaid (R3).

**Primary Dependencies**: nenhuma dependência nova no projeto. Geração pontual da imagem com
`@mermaid-js/mermaid-cli` por `npx` em versão exata, fora de `package.json` (R3). Conferência de
links por script descartável na pasta temporária do mantenedor, sem versionar (R6). Varredura de
segredos com a imagem do Gitleaks já fixada por digest em `frontend-ci.yml` (R5).

**Storage**: N/A (arquivos versionados).

**Testing**: sem build nem testes de aplicação (só documentação; instruções do repositório e
Constituição, "Mudanças exclusivamente documentais"). Validação pelo [quickstart](quickstart.md):
links, existência de comandos, arquivos e variáveis citados, questionário do README, Gitleaks e
busca de valores reais na cópia.

**Target Platform**: página do repositório no GitHub (README renderizado, Mermaid nativo) e
leitura local no editor.

**Project Type**: documentação de um repositório web (backend .NET + frontend React), sem mudança
de código.

**Performance Goals**: N/A. Meta de leitura: README com pouco mais de um terço do tamanho atual (≤ 140
linhas; hoje 389) e primeira tela com o que é e a imagem (SC-002).

**Constraints**: português do Brasil e Constituição IX; placeholders para valores de ambiente;
nenhum IP, domínio, nome real de homologação ou dado pessoal real; nenhuma versão de ferramenta
repetida no README (FR-004); guias de `docs/operacao/` continuam a fonte do detalhe operacional
(FR-015); nenhum workflow muda (FR-024).

**Scale/Scope**: README reescrito; ~12 documentos novos em `docs/` e `SECURITY.md`; ajustes de
links em specs 001/002, `docs/operacao/`, constituição e instruções dos agentes; notas de
histórico nos registros das specs 001/002; roteiro da cópia aberta (execução pelo mantenedor).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Situação | Observação |
|---|---|---|
| I. Arquitetura modular | Passa | Só descreve a arquitetura existente; o mapa reflete os projetos e as dependências reais (`Platform.*`, `App.*`). |
| II. Reutilização e contratos | Passa | O guia de módulo repete as regras da ADR 0005/0009 e aponta para elas; nenhum contrato muda. |
| III. Stack | Passa | Nenhuma versão muda; documentos apontam para `global.json`, `Directory.Packages.props`, `package.json` e `.nvmrc` em vez de repetir números. |
| IV. Single-tenant por deploy | Passa | Mapa e decisões explicam o modelo e o isolamento; nada muda no comportamento. |
| V. API e contratos | Passa | OpenAPI intocado; nenhum `contrato.gen.ts` a regenerar. |
| VI. Segurança e menor privilégio | Passa, com atenção | Cópia aberta exige varredura de segredos e busca de valores reais (FR-016); valores reais ficam fora do repositório e a lista de busca não é versionada (R4). `SECURITY.md` define canal privado (FR-023). |
| VII. Qualidade proporcional ao risco | Passa | Mudança documental: sem build/teste; validação de links, comandos e segredos (quickstart). |
| VIII. Infraestrutura reproduzível | Passa | Guia local e visão de publicação apontam para Compose, scripts e guias versionados; nada novo de infraestrutura. |
| IX. Português Técnico | Passa | Tudo em pt-BR; pasta nova só `docs/assets/` (nome em inglês, R2). |
| X. Evolução controlada | Passa | Sem dependência nova; o `mermaid-cli` roda pontualmente por `npx` com versão exata e não entra no projeto (R3); o verificador de links é descartável (R6). |
| Governança (alteração da constituição) | Passa | Única mudança: o link quebrado para `Resumo.md` (arquivo inexistente) vira texto que explica a origem, emenda PATCH com versão e data atualizadas (R7). |

Sem violações; Complexity Tracking vazio.

**Re-check pós-design (Phase 1)**: mantido. A estrutura de [contracts/estrutura-documentacao.md](contracts/estrutura-documentacao.md)
não cria pasta fora de `docs/assets/`, não acrescenta dependência e mantém `docs/operacao/` como
fonte do detalhe. A [checklist](contracts/checklist-pre-publicacao.md) cobre o princípio VI.

## Project Structure

### Documentation (this feature)

```text
specs/003-documentacao-publicacao/
├── plan.md              # Este arquivo
├── research.md          # Phase 0: decisões R1–R12
├── data-model.md        # Phase 1: documentos, mapa README → destino, registros históricos
├── quickstart.md        # Phase 1: roteiro de validação (revisão de leitura)
├── contracts/
│   ├── estrutura-documentacao.md   # árvore final e seções obrigatórias de cada documento
│   └── checklist-pre-publicacao.md # itens verificáveis e roteiro da cópia sem histórico
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Arquivos do repositório afetados

```text
README.md                         # reescrito: porta de entrada (FR-001–FR-004)
SECURITY.md                       # novo (FR-023)
docs/
├── README.md                     # índice da documentação (FR-006)
├── execucao-local.md             # guia local: caminho principal, alternativos, problemas (FR-005)
├── arquitetura.md                # mapa em Mermaid: 4 visões + regeneração da imagem (FR-007)
├── decisoes-stack.md             # custo e benefício por escolha + custo mensal (FR-008, FR-009)
├── modularizacao.md              # monólito modular, limites, base compartilhada, guia de módulo (FR-010)
├── adocao.md                     # repositório modelo, o que ajustar e manter (FR-011)
├── fluxo-sdd.md                  # etapas, comandos, artefatos e exemplos 001/002 (FR-012, FR-013)
├── referencia-tecnica.md         # conteúdo técnico vindo do README (FR-003)
├── historico-incrementos.md      # roteiro L1–L5 vindo do README (FR-003)
├── preparacao-copia-aberta.md    # checklist + roteiro da cópia sem histórico (FR-016–FR-019, FR-024)
├── assets/
│   ├── arquitetura-destaque.mmd  # fonte do diagrama de destaque
│   └── arquitetura-destaque.svg  # imagem gerada, exibida no README
├── adr/                          # inalteradas, salvo links
├── notas/capacidade-vps.md       # referenciada pela estimativa de custo
└── operacao/
    ├── README.md                 # novo: visão geral de publicação (FR-014)
    └── *.md                      # links ajustados se a varredura da T037 achar algum; registros generalizados se preciso (FR-018)
specs/001-fullstack-foundation/   # nota de histórico; links para o README corrigidos (FR-019, FR-021)
specs/002-administracao-contas-interface/
.specify/memory/constitution.md   # link para Resumo.md (R7)
.github/copilot-instructions.md   # "README, seção E2E" → guia local (FR-022)
.github/skills/frontend/SKILL.md  # idem
.gitleaksignore                   # na cópia aberta: fingerprints de commits antigos removidos (R5)
```

**Structure Decision**: documentos novos ficam direto em `docs/`, sem subpastas além de
`docs/assets/` (R2). `docs/operacao/README.md` é a visão geral de publicação porque o GitHub exibe
o README de uma pasta ao abri-la. Árvore e seções obrigatórias em
[contracts/estrutura-documentacao.md](contracts/estrutura-documentacao.md); destino de cada seção
do README atual no [data-model](data-model.md#3-mapa-readme-atual--destino).

## Complexity Tracking

Sem violações da constituição a justificar.
