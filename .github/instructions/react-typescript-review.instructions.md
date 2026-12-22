---
applyTo: "frontend/src/**/*.ts,frontend/src/**/*.tsx"
---

# Revisão de React e TypeScript

- Tipagem estrita: sem `any`, sem asserção insegura, sem cast cego de string para union (validar contra a
  lista de literais).
- Sem números mágicos: limites, paginação, atrasos e timeouts em constantes nomeadas.
- HTTP só pelo `ClienteApi`; dados do servidor só por TanStack Query (`useQuery`/`useMutation`), sem
  `useState`/`useEffect` para buscar dados e sem store como cache de servidor.
- Chaves de consulta por fábrica do módulo, começando pelo id do dono (`['foundation', ...]`); mutação invalida
  só o prefixo da coleção afetada, nunca a raiz do módulo.
- Lógica de dados em hooks e serviços, não em componentes de apresentação; sem arquitetura de estado paralela.
- Efeitos com dependências completas e cleanup de timers, listeners e requisições abortáveis.
- Erro de consulta nunca vira lista vazia nem dado de fallback; "Tentar novamente" ligado à consulta que falhou.
- Preservar status, `code`, `title` e `traceId` do Problem Details ao embrulhar erros; mensagem genérica só
  quando a API não mandar uma. Código de erro lido do payload, nunca deduzido do texto.
- Relançar cancelamento (`AbortError`) em todo tratador de erro.
- Timeout, perda de resposta ou 502/503/504 em operação não idempotente é resultado incerto: não tratar como
  falha definitiva nem repetir a gravação; reconciliar por leitura.
- Trava de operação em andamento definida antes do primeiro `await`, liberada em `finally`.
- Diálogo com mutação em andamento bloqueia todos os caminhos de fechamento (botão, backdrop, Esc); modal
  mantido montado limpa o estado ao fechar.
- Troca de entidade ou rota reseta o estado do recurso e descarta respostas atrasadas.
- Parâmetros de URL validados e normalizados antes de habilitar consultas; `enabled` usa a mesma
  normalização do construtor da requisição.
- Ação condicionada a dado opcional ou não confiável exige o valor permitido explícito (fail-closed).
- Nunca `dangerouslySetInnerHTML` sem sanitizador aprovado; nunca segredo no frontend.
- Restrições do boilerplate: sem prop `style` (CSP), sem `localStorage`/`sessionStorage`/IndexedDB, sem
  biblioteca que injete `<style>`; componente composto só da biblioteca escolhida pela ADR 0006 §3 (Base UI por
  subpath, `@base-ui/react/<componente>`, sem `select` nem `scroll-area`).
- Tipos do contrato só por `src/api/tipos.ts`, que reexporta `contrato.gen.ts` (gerado por `npm run tipos:gerar`,
  nunca editado à mão); tipo de API escrito à mão em tela ou consulta é defeito.
- Formulários com TanStack Form + Zod (`import * as z from 'zod'`), regras iguais às do servidor; erro do servidor
  por campo pelo `code`, foco no primeiro campo com erro, campos de senha limpos depois da falha.
- A tela não decide regra de negócio: ações e opções oferecidas vêm do servidor (`availableActions`,
  `assignable`), nunca de comparação de permissões ou perfis no navegador.
- Base compartilhada (ADR 0009): `src/components/ui` e `src/components/icons` importam só `react`, `react-dom`,
  `@base-ui/react/*` e a própria base; nada de `@/api`, `@/session`, `@/app`, `@/screens` ou regra de negócio.
- Nomes em Português Técnico; pastas em inglês da lista fechada (`npm run verificar:pastas`).
- Comentários só explicam o porquê não óbvio (restrição, armadilha, decisão que o código não mostra); não repetem o
  que o código diz nem citam tarefa, requisito, gate, decisão de pesquisa ou etapa do SDD (`T123`, `FR-`, `SC-`, `G12`,
  `D59`). Referência durável cabe só para ADR (`ADR 0003`).
