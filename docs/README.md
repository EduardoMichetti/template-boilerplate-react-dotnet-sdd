# Documentação

Índice de toda a documentação do boilerplate, agrupada pelo que você quer fazer; cada documento
tem uma linha dizendo para que serve. A página inicial do repositório é o [README](../README.md).

- [Começar](#começar)
- [Arquitetura e decisões](#arquitetura-e-decisões)
- [Desenvolver](#desenvolver)
- [Operar](#operar)
- [Referência e histórico](#referência-e-histórico)

## Começar

| Documento | Para que serve |
| :--- | :--- |
| [Execução local](execucao-local.md) | Rodar a aplicação a partir de um clone limpo (caminho principal), caminhos alternativos e problemas frequentes. |
| [Adoção](adocao.md) | Criar o seu produto a partir deste repositório modelo: o que ajustar e o que manter. |
| [Fluxo SDD](fluxo-sdd.md) | Evoluir o produto por especificação: etapas, comandos, artefatos e exemplos reais. |

## Arquitetura e decisões

| Documento | Para que serve |
| :--- | :--- |
| [Arquitetura](arquitetura.md) | Mapa da arquitetura em quatro visões: contexto, serviços de uma instalação, backend e frontend. |
| [Decisões de stack](decisoes-stack.md) | Por que cada escolha, alternativas, custo e benefício, e o custo mensal de referência. |
| [Modularização](modularizacao.md) | Monólito modular, limites entre módulos, composição e como acrescentar um módulo de negócio. |
| [Constituição](../.specify/memory/constitution.md) | Regras do projeto, que prevalecem sobre as demais instruções. |

Decisões registradas (ADRs):

| ADR | Decisão |
| :--- | :--- |
| [0001](adr/0001-single-tenant-per-deploy.md) | Single-tenant por deploy: uma instalação e um banco por cliente. |
| [0002](adr/0002-sessoes-e-operacao-acesso-local.md) | Sessões e operação de acesso; [revisão L5](adr/0002-sessoes-e-operacao-acesso-local.md#revisão-l5-2026-12): contas também pela interface, perfis e senha provisória. |
| [0003](adr/0003-tratamento-de-erros-e-validacao.md) | Tratamento de erros e validação. |
| [0004](adr/0004-interface-servida-pela-api.md) | Interface servida pela API. |
| [0005](adr/0005-composicao-de-modulos.md) | Composição de módulos. |
| [0006](adr/0006-stack-de-crescimento-do-frontend.md) | Stack de crescimento do frontend; [revisão L5](adr/0006-stack-de-crescimento-do-frontend.md#revisão-l5-2026-12): guia de consultas, tipos gerados, Base UI, TanStack Form + Zod. |
| [0007](adr/0007-casca-autenticada-e-modulos-no-frontend.md) | Casca autenticada e módulos no frontend. |
| [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) | Publicação e recuperação no Dokploy. |
| [0009](adr/0009-base-compartilhada-fundacao-e-modulos.md) | Base compartilhada, fundação e módulos. |

## Desenvolver

| Documento | Para que serve |
| :--- | :--- |
| [Referência técnica](referencia-tecnica.md) | Identidades do banco, variáveis da instalação, host operacional, interface web, sessão, dados pessoais e CI. |
| [Instruções dos agentes](../.github/copilot-instructions.md) | Regras do repositório para Copilot e Claude Code (o [CLAUDE.md](../CLAUDE.md) importa este arquivo). |
| [Regras por caminho](../.github/instructions/) | Regras de revisão por tipo de arquivo (C#, migrations, testes, React, pipelines). |
| [Skills](../.github/skills/README.md) | Skills técnicas de backend e frontend e a fronteira com o Speckit. |

## Operar

| Documento | Para que serve |
| :--- | :--- |
| [Visão geral de publicação](operacao/README.md) | O que contratar, ordem de leitura dos guias e critério de "no ar". |
| [Preparação do ambiente](operacao/preparacao-ambiente.md) | Servidor, painel, DNS, armazenamento de cópias, avisos e registro de imagens. |
| [Publicação e atualização](operacao/publicacao.md) | Publicar uma empresa, agendar a limpeza de sessões e atualizar a versão publicada. |
| [Cópias, restauração e recuperação](operacao/recuperacao.md) | Cópias por empresa, restauração validada, liberação e reconstrução após perda do servidor. |
| [Registro dos ensaios](operacao/ensaios-restauracao.md) | Ensaios de restauração realizados. |
| [Capacidade do servidor](notas/capacidade-vps.md) | Quantas instalações cabem num servidor e com quais recursos. |

## Referência e histórico

| Documento | Para que serve |
| :--- | :--- |
| [Histórico de incrementos](historico-incrementos.md) | Incrementos entregues e o que a fundação não entrega. |
| [Preparação da cópia aberta](preparacao-copia-aberta.md) | Roteiro e checklist para publicar uma cópia sem histórico. |
| Spec 001 — fundação | [spec.md](../specs/001-fullstack-foundation/spec.md), [plan.md](../specs/001-fullstack-foundation/plan.md), [tasks.md](../specs/001-fullstack-foundation/tasks.md), [arquitetura detalhada](../specs/001-fullstack-foundation/architecture.md). |
| Spec 001 — modelo de dados | [data-model.md](../specs/001-fullstack-foundation/data-model.md): modelo de dados, roles e configuração. |
| Spec 001 — contrato HTTP | [openapi.json](../specs/001-fullstack-foundation/contracts/openapi.json), servido em `/openapi/v1.json`; continua o contrato vigente. |
| Spec 001 — operação | [operations.md](../specs/001-fullstack-foundation/contracts/operations.md): EF CLI, identidades técnicas, host operacional e composição de módulos. |
| Spec 001 — interface | [ui.md](../specs/001-fullstack-foundation/contracts/ui.md): telas, erros, nova entrada, abas e E2E. |
| Spec 001 — validação | [quickstart.md](../specs/001-fullstack-foundation/quickstart.md): roteiro de validação e matriz de aceite. |
| Spec 002 — administração de contas, tema e responsivo | [spec.md](../specs/002-administracao-contas-interface/spec.md), [plan.md](../specs/002-administracao-contas-interface/plan.md), [tasks.md](../specs/002-administracao-contas-interface/tasks.md), [quickstart.md](../specs/002-administracao-contas-interface/quickstart.md). |
| Spec 002 — contratos | [operations.md](../specs/002-administracao-contas-interface/contracts/operations.md) (rotas de contas e CLI alterada) e [ui.md](../specs/002-administracao-contas-interface/contracts/ui.md) (telas). |
