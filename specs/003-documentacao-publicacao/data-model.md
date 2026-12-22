# Data Model: Documentação de entrada e preparação da publicação aberta

**Data**: 2026-12-21 | **Plano**: [plan.md](plan.md)

Não há dados persistidos. As "entidades" são documentos e registros; este arquivo define seus
atributos, regras e relações para que tarefas e revisão confiram o mesmo modelo.

## 1. Entidades

### Documento de entrada

- **Atributos**: caminho; público (visitante, adotante, mantenedor); finalidade (uma frase);
  seções obrigatórias ([contracts/estrutura-documentacao.md](contracts/estrutura-documentacao.md));
  documentos que aponta e que apontam para ele.
- **Regras**: pt-BR; placeholders para valores de ambiente; não cita PR, commit nem branch;
  versões de ferramentas só por link para o arquivo que as fixa; todo link relativo resolve
  (FR-020, FR-021, FR-004).
- **Instâncias**: `README.md`, `SECURITY.md`, `docs/README.md`, `docs/execucao-local.md`,
  `docs/arquitetura.md`, `docs/decisoes-stack.md`, `docs/modularizacao.md`, `docs/adocao.md`,
  `docs/fluxo-sdd.md`, `docs/referencia-tecnica.md`, `docs/historico-incrementos.md`,
  `docs/preparacao-copia-aberta.md`, `docs/operacao/README.md`.

### Documento existente (fonte de detalhe)

- **Atributos**: caminho; o que muda (só links, nota de histórico, generalização).
- **Regras**: conteúdo técnico preservado; `docs/operacao/*.md` continua a fonte dos comandos de
  publicação (FR-015).
- **Instâncias**: ADRs `docs/adr/0001`–`0009`, `docs/operacao/{preparacao-ambiente,publicacao,
  recuperacao,ensaios-restauracao}.md`, `docs/notas/capacidade-vps.md`, specs 001 e 002,
  `.specify/memory/constitution.md`, instruções dos agentes.

### Diagrama

- **Atributos**: visão (contexto, serviços da instalação, backend, frontend, destaque); fonte
  (bloco Mermaid ou `.mmd`); imagem gerada (só o destaque).
- **Regras**: nomes iguais aos do código (projetos, serviços do Compose, pastas); a imagem de
  destaque é regenerada sempre que a fonte `.mmd` muda, no mesmo conjunto de alterações (FR-007).

### Registro histórico

- **Atributos**: arquivo; tipo (checkpoint, registro de aceite, ensaio, status de plano);
  contém referência a PR/commit/branch (sim/não); contém valor de ambiente (deve ser não).
- **Regras**: ganha nota de histórico no topo do arquivo; links clicáveis para o histórico privado
  viram texto; valores de ambiente reais não podem existir (R4, R12).
- **Instâncias**: `specs/001-fullstack-foundation/{plan,tasks,spec,research}.md`,
  `specs/002-administracao-contas-interface/{plan,tasks}.md`,
  `docs/operacao/ensaios-restauracao.md`.

### Item da checklist de pré-publicação

- **Atributos**: id (`P01`…); o que verifica; como verificar (comando ou conferência); resultado
  esperado; resultado registrado.
- **Regras**: todo item tem verificação objetiva; nenhum resultado registrado cita valor real
  ([contracts/checklist-pre-publicacao.md](contracts/checklist-pre-publicacao.md)).

### Cópia aberta

- **Estados**: `gerada` (diretório separado, commit único) → `verificada` (checklist inteira
  passou) → `publicada` (mantenedor enviou ao repositório aberto e o marcou como modelo) →
  `original privado` (mantenedor trocou a visibilidade do repositório atual).
- **Regras**: só arquivos versionados do estado atual (`git archive` de `HEAD`), nenhum arquivo
  ignorado; transição para `publicada` só a partir de `verificada`; as transições `publicada` e
  `original privado` são manuais do mantenedor (FR-017).

## 2. Relações

```text
README.md ──► docs/README.md ──► todos os documentos de entrada
README.md ──► docs/assets/arquitetura-destaque.svg ◄── gerada de ── arquitetura-destaque.mmd
docs/arquitetura.md ──► ADRs 0001, 0004, 0005, 0007, 0008, 0009
docs/decisoes-stack.md ──► todas as ADRs + docs/notas/capacidade-vps.md
docs/modularizacao.md ──► ADRs 0005, 0007, 0009 + backend/tests/Modules/
docs/fluxo-sdd.md ──► constituição, specs 001/002, .github/{copilot-instructions.md,instructions,skills}
docs/operacao/README.md ──► docs/operacao/{preparacao-ambiente,publicacao,recuperacao}.md
docs/preparacao-copia-aberta.md ──► contrato da checklist (conteúdo transcrito, não link para specs)
```

Regra de cobertura: toda ADR é apontada por `docs/decisoes-stack.md` ou `docs/arquitetura.md`
(SC-006).

## 3. Mapa README atual → destino

Cobre SC-007: cada seção do README atual tem destino; nada é descartado sem destino.

| Seção do README atual | Destino |
|---|---|
| Título e frase de abertura | README novo (reescrita curta) |
| Tabela "Documentos de referência" | `docs/README.md` (índice) e `docs/fluxo-sdd.md` (specs) |
| Arquitetura (lista) | `docs/arquitetura.md`; resumo de 3–4 linhas no README |
| Identidades do PostgreSQL por instalação | `docs/referencia-tecnica.md` §Identidades; visão 2 de `docs/arquitetura.md` |
| Roteiro de incrementos (tabela L1–L5) | `docs/historico-incrementos.md` |
| "O que a fundação não entrega" | README §O que não vem (resumo) e `docs/historico-incrementos.md` (lista completa) |
| Pré-requisitos | `docs/execucao-local.md` §Pré-requisitos |
| Build e testes (backend, suítes, nuget.config) | `docs/execucao-local.md` §Testes do backend |
| Execução local A/B: variáveis privadas e tabela | `docs/execucao-local.md` §Duas instalações; tabela de variáveis em `docs/referencia-tecnica.md` §Variáveis da instalação |
| Subir PostgreSQL e migration inicial; recriar banco; nota L2.1 | `docs/execucao-local.md` (caminho principal e §Problemas frequentes); nota L2.1 em `docs/historico-incrementos.md` |
| Contas pelo host operacional (tabela de comandos e regras) | `docs/referencia-tecnica.md` §Host operacional |
| Subir a API (curl de health/openapi/tenant) | `docs/execucao-local.md` |
| Alternativa: API no host | `docs/execucao-local.md` §API fora de containers |
| Interface web (L3): mesma origem, cabeçalhos, nova versão, navegadores, armazenamento, nova entrada, abas, casca, dados, tipos gerados | `docs/referencia-tecnica.md` §Interface web |
| Administração de contas, minha conta e tema (L5) | `docs/referencia-tecnica.md` §Interface web — contas, minha conta e tema |
| Desenvolvimento do frontend (comandos, proxy, hook, orçamento) | `docs/execucao-local.md` §Desenvolvimento do frontend; orçamento também em `docs/referencia-tecnica.md` §Qualidade |
| E2E (Chromium + axe) | `docs/execucao-local.md` §E2E |
| Explorar a interface na stack local | `docs/execucao-local.md` §Stack de exploração |
| Módulos (composição no backend) | `docs/modularizacao.md` (guia e códigos de erro) |
| Sessão, HTTPS e chaves | `docs/referencia-tecnica.md` §Sessão, HTTPS e chaves |
| Publicação e recuperação (L4): tabela de guias e resumo do desenho | `docs/operacao/README.md` |
| Dados pessoais | `docs/referencia-tecnica.md` §Dados pessoais |
| Qualidade e CI | `docs/referencia-tecnica.md` §Qualidade e CI |

## 4. Referências externas ao README que mudam

| Origem | Hoje aponta para | Passa a apontar para |
|---|---|---|
| `specs/001-fullstack-foundation/contracts/operations.md:299` | `README.md#3-contas-e-permissões-pelo-host-operacional-perfil-operations` (âncora já quebrada) | `docs/referencia-tecnica.md` §Host operacional |
| `specs/001-fullstack-foundation/quickstart.md` (topo do Caminho SC-001) | — | nota: versão vigente em `docs/execucao-local.md` |
| `.github/copilot-instructions.md` (comandos canônicos) | "README, seção E2E" | `docs/execucao-local.md` §E2E |
| `.github/skills/frontend/SKILL.md` | "README, seção E2E" | `docs/execucao-local.md` §E2E |
| `.specify/memory/constitution.md:7` | `../../Resumo.md` (inexistente) | texto sem link (R7) |

A lista completa sai da conferência de links do quickstart; esta tabela registra as conhecidas no
plano.
