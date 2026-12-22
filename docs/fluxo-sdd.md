# Fluxo SDD: evoluir o produto por especificação

Este guia descreve como uma funcionalidade nasce neste repositório (especificação, plano,
tarefas, implementação), qual comando faz cada etapa, o que ela produz e onde ver um exemplo
real. SDD, *spec-driven development*, é o desenvolvimento orientado a especificação: a spec diz
o que e por quê, o plano diz como, as tarefas dizem em que ordem, e só então vem o código.

- [1. O que é e quando usar](#1-o-que-é-e-quando-usar)
- [2. Etapas, comandos e exemplos reais](#2-etapas-comandos-e-exemplos-reais)
- [3. Onde ficam](#3-onde-ficam)
- [4. Sem agente de código](#4-sem-agente-de-código)
- [5. Boas práticas do repositório](#5-boas-práticas-do-repositório)

## 1. O que é e quando usar

O fluxo é do [Speckit](https://github.com/github/spec-kit), já instalado no repositório. A regra
de fronteira está em [`.github/copilot-instructions.md`](../.github/copilot-instructions.md) e em
[`.github/skills/README.md`](../.github/skills/README.md):

| O que você vai fazer | Caminho |
| :--- | :--- |
| **Funcionalidade de produto**: tela, endpoint de negócio, módulo, mudança de regra ou de escopo | Fluxo Speckit (`/speckit-specify` → `plan` → `tasks` → `implement`), numa branch `NNN-nome-da-funcionalidade` |
| **Ajuste técnico de repositório**: correção, dependência, CI, documentação, refatoração sem mudança de comportamento | Branch e pull request normais, sem spec |
| **Problema técnico numa área** (backend ou frontend) | Skill da área (`backend` ou `frontend`), que aponta para as regras do código |

Na dúvida, pergunte se alguém precisaria decidir **o que** o sistema deve fazer. Se sim, é
produto e começa pela spec. Uma spec curta custa menos que refazer uma funcionalidade que
ninguém concordou em construir.

## 2. Etapas, comandos e exemplos reais

Os comandos abaixo são as skills de [`.claude/skills/`](../.claude/skills/) (Claude Code) e de
[`.github/skills/`](../.github/skills/) (Copilot); nos dois, o nome é o mesmo. Cada comando lê o
resultado do anterior, e todos gravam em `specs/NNN-nome/`.

| Etapa | Comando | Entrada | Artefato | Exemplo real |
| :--- | :--- | :--- | :--- | :--- |
| Especificar | `/speckit-specify` | Descrição da funcionalidade em linguagem natural | `spec.md`: histórias de usuário, requisitos (`FR-`), critérios de sucesso (`SC-`) e `checklists/requirements.md` | [`spec.md` da 001](../specs/001-fullstack-foundation/spec.md), [`spec.md` da 002](../specs/002-administracao-contas-interface/spec.md) |
| Esclarecer | `/speckit-clarify` | A `spec.md` com lacunas | Até cinco perguntas objetivas, com as respostas gravadas na seção "Clarifications" da própria spec | seção "Clarifications" da [`spec.md` da 001](../specs/001-fullstack-foundation/spec.md#clarifications) e da [002](../specs/002-administracao-contas-interface/spec.md#clarifications) |
| Planejar | `/speckit-plan` | A spec esclarecida e a constituição | `plan.md`, `research.md` (decisões e alternativas), `data-model.md`, `contracts/` e `quickstart.md` (roteiro de aceite) | [`plan.md`](../specs/001-fullstack-foundation/plan.md), [`research.md`](../specs/001-fullstack-foundation/research.md), [`data-model.md`](../specs/001-fullstack-foundation/data-model.md), [`contracts/`](../specs/001-fullstack-foundation/contracts/), [`quickstart.md`](../specs/001-fullstack-foundation/quickstart.md) |
| Gerar tarefas | `/speckit-tasks` | O plano e os documentos de apoio | `tasks.md`: tarefas numeradas (`T001`…), em fases, com dependências e o arquivo de cada uma | [`tasks.md` da 002](../specs/002-administracao-contas-interface/tasks.md) |
| Analisar | `/speckit-analyze` | `spec.md`, `plan.md` e `tasks.md` | Relatório de inconsistências entre os três, sem alterar arquivo; as correções aceitas viram decisões registradas no `tasks.md` | tabela de decisões G39 e G40 no [`tasks.md` da 001](../specs/001-fullstack-foundation/tasks.md) |
| Implementar | `/speckit-implement` | O `tasks.md` | O código, os testes e as tarefas marcadas `[x]`, com o registro de cada checkpoint | registros de checkpoint no [`tasks.md` da 001](../specs/001-fullstack-foundation/tasks.md) e da [002](../specs/002-administracao-contas-interface/tasks.md) |
| Convergir | `/speckit-converge` | O código existente contra a spec, o plano e as tarefas | Tarefas novas no fim do `tasks.md` para o que ainda não foi construído | sem exemplo na 001 nem na 002 |
| Checklist | `/speckit-checklist` | Um tema de qualidade (por exemplo, segurança ou acessibilidade) | `checklists/<tema>.md`, com itens que testam se os **requisitos** estão bem escritos | [`checklists/requirements.md`](../specs/001-fullstack-foundation/checklists/requirements.md) |
| Constituição | `/speckit-constitution` | Princípios novos ou alterados | Atualiza a [constituição](../.specify/memory/constitution.md) | versão e data da última emenda no rodapé do arquivo |

Duas observações sobre o uso:

- **Sequência.** A ordem usual é especificar → esclarecer → planejar → gerar tarefas → analisar →
  implementar. Esclarecer e analisar são opcionais, mas baratos: pegam o erro antes do código.
  `/speckit-taskstoissues` está marcado como obsoleto nas skills e não faz parte do fluxo.
- **Fluxo completo.** O Speckit também traz o roteiro "Full SDD Cycle"
  ([`.specify/workflows/speckit/workflow.yml`](../.specify/workflows/speckit/workflow.yml)),
  que encadeia especificar, planejar, gerar tarefas e implementar com pontos de revisão.

## 3. Onde ficam

O que orienta o trabalho (seu e dos agentes) fica em lugares fixos:

| O que | Onde |
| :--- | :--- |
| Constituição (prevalece sobre o resto) | [`.specify/memory/constitution.md`](../.specify/memory/constitution.md) |
| Decisões de arquitetura (ADRs) | [`docs/adr/`](adr/) |
| Instruções gerais dos agentes | [`.github/copilot-instructions.md`](../.github/copilot-instructions.md), fonte única; o [`CLAUDE.md`](../CLAUDE.md) a importa e lista as regras por caminho |
| Regras de revisão por tipo de arquivo | [`.github/instructions/`](../.github/instructions/) (`applyTo` no cabeçalho diz que caminhos cada uma cobre) |
| Skills técnicas (`backend`, `frontend`) | [`.github/skills/`](../.github/skills/), fonte do conteúdo; o Claude Code lê uma cópia curta em [`.claude/skills/`](../.claude/skills/) que aponta para ela |
| Skills do Speckit (`speckit-*`) | [`.github/skills/`](../.github/skills/) e [`.claude/skills/`](../.claude/skills/); são geradas pelo Speckit, não as edite à mão |
| Prompt de revisão do que está em stage | [`.github/prompts/revisar-staged.prompt.md`](../.github/prompts/revisar-staged.prompt.md) (`/revisar-staged` no Claude Code) |
| Template de pull request | [`.github/pull_request_template.md`](../.github/pull_request_template.md) |
| Templates e scripts do Speckit | [`.specify/templates/`](../.specify/templates/) e [`.specify/scripts/powershell/`](../.specify/scripts/powershell/) |
| Specs de cada funcionalidade | [`specs/`](../specs/), uma pasta por funcionalidade, em ordem numérica |

Se as instruções e a constituição divergirem, vale a constituição, depois as ADRs. Mudou uma
regra? Atualize a fonte, não uma cópia.

## 4. Sem agente de código

Os comandos `/speckit-*` automatizam a leitura e a escrita dos documentos, mas o método não
depende deles. Sem um agente, siga a mesma ordem à mão, com os templates de
[`.specify/templates/`](../.specify/templates/):

1. Crie a pasta `specs/NNN-nome-da-funcionalidade/` numa branch com o mesmo nome.
2. Copie [`spec-template.md`](../.specify/templates/spec-template.md) para `spec.md` e preencha
   histórias, requisitos e critérios de sucesso. Resolva ou registre cada ponto marcado
   `NEEDS CLARIFICATION` antes de seguir.
3. Copie [`plan-template.md`](../.specify/templates/plan-template.md) para `plan.md` e escreva o
   plano, conferindo-o contra a constituição. Registre as decisões e as alternativas em
   `research.md`, o modelo de dados em `data-model.md`, os contratos em `contracts/` e o roteiro
   de aceite em `quickstart.md`.
4. Copie [`tasks-template.md`](../.specify/templates/tasks-template.md) para `tasks.md` e liste as
   tarefas por fase, cada uma com o arquivo que altera.
5. Se quiser uma checklist de qualidade dos requisitos, parta de
   [`checklist-template.md`](../.specify/templates/checklist-template.md).
6. Implemente tarefa por tarefa, marque `[x]` e registre cada checkpoint, como descrito abaixo.

Os dois caminhos geram os mesmos arquivos, então dá para começar à mão e passar a usar o agente
depois, ou o contrário.

## 5. Boas práticas do repositório

Estas regras vêm das instruções do repositório e do jeito como as specs 001 e 002 foram feitas:

- **Fases com checkpoint.** Divida o `tasks.md` em fases curtas. Ao fim de cada uma, marque as
  tarefas `[x]` e preencha o "Registro do checkpoint": o que foi conferido, o resultado e as
  pendências. Os registros do [`tasks.md` da 002](../specs/002-administracao-contas-interface/tasks.md)
  são um modelo.
- **Aceite antes de seguir.** Cada spec tem um roteiro de aceite (`quickstart.md`). Uma fase só
  fecha com o aceite conferido, não com a existência de arquivos.
- **Validação proporcional ao impacto.** Durante o trabalho, rode lint e testes só do que mudou;
  os gates completos entram quando a mudança toca dependências, configuração ou fundação
  compartilhada. Só documentação não exige lint, teste nem build. A tabela completa está em
  "Validação incremental" no [`.github/copilot-instructions.md`](../.github/copilot-instructions.md).
- **Teste junto do comportamento.** Mudança de comportamento exige teste, e teste de sucesso
  confere o conteúdo retornado, não só o status.
- **Contrato e tipos no mesmo conjunto de alterações.** Mudou o contrato HTTP? Atualize o OpenAPI
  e regenere os tipos do frontend no mesmo trabalho.
- **Nenhum commit, push ou pull request sem autorização.** Isso vale para pessoas e para
  agentes: o agente propõe, quem mantém o repositório decide. Cada pull request segue o
  [template](../.github/pull_request_template.md): objetivo, riscos, evidências e impacto em
  contratos.
- **Dependência nova só com justificativa aprovada** (Constituição X).
- **Nada de dado real nos documentos.** Use placeholders (`<dominio>`, `<IdTenant>`) em vez de
  valores de ambiente, e nunca registre senha, token ou dado pessoal.
