# Histórico de incrementos

Registro do que cada incremento entregou e do que a fundação não entrega. O detalhe de cada incremento está nas specs [001](../specs/001-fullstack-foundation/spec.md) (L1–L4) e [002](../specs/002-administracao-contas-interface/spec.md) (L5).

- [Roteiro de incrementos](#roteiro-de-incrementos)
- [O que a fundação não entrega](#o-que-a-fundação-não-entrega)
- [Nota da L2.1: migration regenerada](#nota-da-l21-migration-regenerada)

## Roteiro de incrementos

| Incremento | Escopo | Status |
| :---: | :--- | :---: |
| **L1** | Fundação do backend e persistência: modelo de usuários/permissões, migrations versionadas, liveness/readiness, Compose local e CI. | **Concluído** |
| **L2** | Autenticação e acesso local ao tenant: sessão por cookie revogável, antiforgery, `/me` e `/context`, host operacional de contas/permissões e `sessao limpar`. | **Concluído** |
| **L2.1** | Sessão por inatividade (padrão 30 min) + teto absoluto (padrão 600 min), registro de uso, motivo da negação só no log, limpeza pela expiração efetiva e contrato 2.1.0. | **Concluído** |
| **L3** | Interface web de acesso (React + TypeScript + Vite) servida pela API, casca autenticada, nova entrada no próprio local, composição de módulos no backend, E2E bloqueantes e CI do frontend. | **Concluído** |
| **L4** | Publicação por empresa no Dokploy/VPS (homologação) com imagens validadas no GHCR privado, HTTPS, cópias externas no R2 e restauração validada por empresa, atualização da versão publicada com primeira migration incremental (v2) e agendamento externo de `sessao limpar` com aviso de falha. | **Concluído** (homologação; produção de um produto derivado exige nova execução por outro operador, SC-007) |
| **L5** | Administração de contas pela interface (lista, criação, detalhe e ações) com perfis fixos `administrador`/`usuario` no lugar das concessões individuais, senha provisória de 7 dias, conta de suporte protegida, minha conta (nome e troca de senha), tema claro/escuro salvo no servidor, layout responsivo, kit visual `src/components/ui`, tipos do contrato gerados por script e regras da base compartilhada (ADR 0009). Migration incremental `PerfisAdministracaoContas`, contrato 2.5.0. | **Concluído** (na `main`, imagens v3 publicadas; atualização da homologação de A e B fora do aceite) |

## O que a fundação não entrega

Cadastro público, reset de senha por email/HTTP, JWT/refresh, listagem de tenants, perfis por empresa (os perfis são fixos; o desenho deixa a porta aberta), exclusão definitiva de conta, módulos de negócio (só o mecanismo e um módulo sintético de teste), módulos no frontend (entram com o primeiro módulo de negócio real, [ADR 0007 §4](adr/0007-casca-autenticada-e-modulos-no-frontend.md)), ambiente de produção (a L4 publica só a homologação) e monitoramento externo do agendador.

## Nota da L2.1: migration regenerada

A migration inicial `EsquemaInicialAcessoTenant` foi regenerada (sem publicação nem dados a preservar). Um banco criado antes da L2.1 é **recusado** pelo tooling e pela readiness como histórico desconhecido; recrie A e B com `down --volumes` ([como recriar o banco](execucao-local.md#recriar-o-banco-local-do-zero), com o `--project-name`/`--env-file` de cada instalação) e reaplique a migration.
