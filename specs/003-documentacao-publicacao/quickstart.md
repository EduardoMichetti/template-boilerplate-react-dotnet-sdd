# Quickstart: validação da documentação e da cópia aberta

**Spec**: [spec.md](spec.md) | **Plano**: [plan.md](plan.md)

O aceite é por revisão de leitura (Clarifications de 2026-12-21): nada da aplicação é executado.
Mudança só de documentação dispensa build e testes. Registrar cada resultado no `tasks.md`, sem
valores reais.

## Pré-requisitos

- Branch `003-documentacao-publicacao` com as mudanças.
- Node.js (já usado no frontend) para o verificador de links descartável (R6).
- Docker para a imagem do Gitleaks (V6) e, no passo de imagem, o `npx` do `mermaid-cli` (R3).
- Lista de valores reais de homologação no cofre do mantenedor (V7), nunca no repositório.

## V1. README como porta de entrada (SC-001, SC-002)

1. Abrir o README renderizado (prévia do editor ou GitHub da branch).
2. Conferir a ordem e as seções do [contrato](contracts/estrutura-documentacao.md#readmemd-raiz--fr-001fr-004-fr-023).
   Conferir também que os badges são estáticos e sem versão, que a seção "Engenharia e qualidade"
   descreve verificações por tipo, sem contagem, e que a legenda da imagem leva ao mapa completo.
3. Responder só com o README e anotar o trecho de cada resposta:
   1. O que é o boilerplate?
   2. Qual é o modelo de implantação?
   3. O que já vem pronto?
   4. Qual é a ordem das etapas do clone até o produto no ar?
   5. Onde está o detalhe de cada etapa?
4. Contar linhas: `(Get-Content README.md).Count` ≤ 140.

**Esperado**: 5 de 5 respondidas com trecho; imagem e frase do que é na primeira tela; ≤ 140 linhas.

## V2. Guia local completo e com comandos existentes (SC-003)

1. Ler o caminho principal de `docs/execucao-local.md` do clone à entrada pela interface e
   conferir que ele não remete a outro documento para completar o caminho.
2. Para cada comando, arquivo, script e variável citado no guia, conferir no repositório:
   caminhos com `Test-Path`; `npm run <x>` em `frontend/package.json`; serviços e perfis em
   `infra/compose.yaml`; variáveis em `infra/.env.example`; subcomandos da CLI no contrato de
   operações (`specs/001-fullstack-foundation/contracts/operations.md`).
3. Comparar o caminho principal com o "Caminho SC-001" do quickstart da 001 e justificar cada
   diferença.

**Esperado**: 100% dos itens existem; diferenças justificadas; conferência registrada.

## V3. Links (SC-004)

1. Rodar o verificador descartável (R6) sobre todos os `.md` versionados.
2. Corrigir e repetir até zerar.

**Esperado**: 0 links relativos ou âncoras quebrados.

## V4. Conteúdo e cobertura (SC-006, SC-007)

1. Conferir cada linha do [mapa README → destino](data-model.md#3-mapa-readme-atual--destino):
   o conteúdo está no destino.
2. Conferir que toda ADR (0001–0009) é apontada por `docs/decisoes-stack.md` ou
   `docs/arquitetura.md`.
3. Conferir em `docs/decisoes-stack.md` que cada escolha do FR-008 tem custo, benefício e
   alternativa, e que a estimativa de custo tem data.
4. Conferir os demais documentos contra o contrato de estrutura.

**Esperado**: nenhuma seção do README antigo sem destino; 9 de 9 ADRs referenciadas; todas as
escolhas completas.

## V5. Diagramas (FR-007)

1. Prévia do GitHub (ou do editor com Mermaid) desenha as quatro visões sem erro.
2. Regenerar o SVG com o comando documentado e conferir que `git diff` do `.svg` é vazio ou
   esperado.
3. Conferir nomes dos diagramas contra o código (projetos em `backend/Boilerplate.slnx`,
   serviços em `infra/compose.yaml` e `infra/dokploy/compose.publicacao.yaml`, pastas em
   `frontend/src`).

**Esperado**: desenhos sem erro; SVG em dia com a fonte; nomes iguais aos do código.

## V6. Cópia sem histórico e checklist (SC-005)

1. Ensaio feito pelo agente: seguir o roteiro do
   [contrato da checklist](contracts/checklist-pre-publicacao.md#roteiro), passos 2 a 5, num
   diretório temporário fora do repositório.
2. Aplicar P01–P14 e registrar o resultado de cada item.
3. P02: o agente entrega o comando de busca e o mantenedor o roda no próprio terminal, colando a
   lista de valores reais só ali (variável da sessão, nunca arquivo do repositório nem a conversa
   com o agente); o mantenedor informa apenas se houve ocorrência. Ao fim, a variável é apagada e
   a pasta temporária removida.

**Esperado**: todos os itens passam; nenhum valor real nos registros. Os passos 6 e 7 do roteiro
ficam com o mantenedor.

## V7. Fechamento

- Instruções dos agentes atualizadas (FR-022): sem "README, seção E2E".
- Constituição com o link para `Resumo.md` resolvido e versão PATCH (R7).
- Workflows sem diferença (FR-024).
- Informar o que passou, o que falhou e o que não foi executado (execução de ponta a ponta do guia
  local, por decisão da spec).
