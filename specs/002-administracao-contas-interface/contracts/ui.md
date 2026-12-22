# Contrato da interface — L5 (contas, minha conta, tema, responsivo)

**Date**: 2026-12-15 | **Status**: alvo L5, não implementado.
**Base**: [ui.md da 001](../../001-fullstack-foundation/contracts/ui.md). Casca, estados, erros
por categoria, nova entrada, várias abas, acessibilidade e privacidade continuam como lá,
salvo o que esta página acrescenta ou revisa.
**References**: [spec US8–US10, FR-040–FR-068](../spec.md), [pesquisa D53–D56, D67–D72](../research.md),
[contrato alvo](openapi-alvo.json), [operações](operations.md).

Somente pt-BR. Textos são a intenção; a redação final pode variar sem mudar a categoria. A
interface apresenta o que a API responde: ações oferecidas vêm de `availableActions`, itens de
navegação das permissões de `/context`; o servidor continua a barreira.

## 1. Rotas (acrescentadas)

| URL | Casca | Comportamento |
|---|---|---|
| `/contas` | dentro | lista; exige `foundation.accounts.read` em `/context`, senão “Sem permissão” (403 da API também leva a esse estado) |
| `/contas/nova` | dentro | formulário de criação; exige `foundation.accounts.manage`, senão “Sem permissão” |
| `/contas/:id` | dentro | detalhe com ações; id inválido ou 404 → “Conta não encontrada” com link para a lista |
| `/minha-conta` | dentro | nome (editável), e-mail (só leitura), perfil, tema, link “Trocar minha senha” |
| `/minha-conta/senha` | dentro | trocar a própria senha |
| `/trocar-senha` | fora (layout simples) | troca obrigatória da senha provisória (§4); com senha definitiva, redireciona para `/contexto` |

Telas de contas e minha conta são carregadas sob demanda (`React.lazy`), com o indicador de
carregamento dentro do `<main>`.

## 2. Casca (revisões)

| Parte | Mudança |
|---|---|
| Navegação | item **“Contas”** (`/contas`) depois de “Meu acesso”, só com `foundation.accounts.read` em `permissions`; nas três faixas da 001 |
| Barra do usuário | nome do usuário vira link para **“Minha conta”**; ao lado, seletor **“Tema”** (`<select>` nativo com rótulo visível: Sistema, Claro, Escuro) e **Sair**; abaixo de `md`, nome e tema vão para o topo do painel “Menu” e **Sair** fica no cabeçalho, como na 001 (decisão da B4, 2026-12-19: o E2E da L3 encontra “Sair” sem abrir o painel em nenhuma faixa). Link **“Trocar minha senha”** em “Minha conta” |
| Avisos | região de avisos (Toast) nas telas de contas e minha conta; aviso de tema não salvo com `role="alert"` na barra |

## 3. Telas de contas

### 3.1 Lista (`/contas`)

- **Barra de filtros**: busca (nome ou e-mail; aplicada sozinha 400 ms depois da última tecla, a
  partir de 1 caractere; apagar o texto ou o × do campo busca na hora; Enter e o botão “Buscar”
  aplicam na hora — T368, decisão do mantenedor de 2026-12-20), situação
  (Todas, Ativa, Bloqueada, Desativada), perfil (Todos + perfis de `GET /profiles`), último
  acesso (Qualquer, Nunca entrou, Mais de 30 dias, Mais de 90 dias), ordem (Nome, Último
  acesso). Selects nativos. Botão “Limpar filtros”.
- **Endereço**: `?busca=&situacao=ativa|bloqueada|desativada&perfil=<codigo>&acesso=nunca|30|90&ordem=nome|acesso&pagina=N`.
  Valor inválido é ignorado (vira o padrão); página inválida vira 1. Mudar filtro volta à
  página 1. Voltar e recarregar mantêm a visão. A busca automática substitui a entrada do
  histórico (o “Voltar” não passa por cada tecla). O total (“N contas”) é `role="status"`,
  anunciado quando a lista muda.
- **Itens** (mesmas informações nas duas variantes): nome, e-mail, perfil, selo de situação
  (com “até 14:35” no bloqueio temporário), selo “Suporte”, selo de senha (“Senha provisória
  pendente” ou “Senha provisória vencida”), criada em, último acesso (“15/12/2026”, “Nunca
  entrou” ou “Sem registro”). Nome é link para o detalhe. Botão **“Ações”** (nome acessível
  “Ações da conta de <nome>”) só com `foundation.accounts.manage` e fora da própria conta: abre
  o **diálogo de ações** (§3.5) com as mesmas ações do detalhe, feitas ali mesmo, sem sair da
  lista (B6, 2026-12-20; substitui a decisão (1) da B4, que levava ao detalhe com a ação
  aberta e obrigava a escolher a mesma ação duas vezes).
- **Variantes** (D68): ≥ `lg`, `<table>` com `<caption>` visualmente oculta, `<th scope="col">`
  e nome como `<th scope="row">`; < `lg`, lista de cartões (`<ul>` de `<li>` com `<article>`
  e título). Só a variante da largura atual é montada.
- **Paginação**: “Página N de M”, anterior/próxima e total de contas; a página anterior fica
  visível e esmaecida enquanto a próxima carrega (`aria-busy` na região).
- **Vazio**: sem contas na busca → “Nenhuma conta encontrada” + “Limpar filtros”; página além
  da última → “Esta página não existe” + “Ir para a primeira página”.
- Botão **“Nova conta”** só com `foundation.accounts.manage`.

### 3.2 Criação (`/contas/nova`)

Campos: nome de exibição, e-mail de login, perfil (`<select>` nativo só com perfis
`assignable`), senha inicial e confirmação. Regras da senha visíveis antes do envio (12 a 128
caracteres, maiúscula, minúscula, número e símbolo) e aviso “A pessoa vai trocar esta senha no
primeiro acesso; ela vale por 7 dias. Entregue-a por um canal seguro.” Validação no cliente
(Zod) igual à do servidor; erros por campo ligados por `aria-describedby`, foco no primeiro
campo com erro. Sucesso: aviso “Conta criada” e navegação para o detalhe.

### 3.3 Detalhe (`/contas/:id`)

Mostra tudo do item mais: bloqueio administrativo e motivo, desativação e motivo (ou
“Definida pelo procedimento restrito”), prazo da senha provisória, primeiro acesso concluído,
última alteração. Ações: botão **“Ações”** (o mesmo da lista) quando `availableActions` não
vem vazia, abrindo o diálogo de ações (§3.5) com o detalhe já carregado; nenhuma ação na
própria conta (com o texto “Para alterar a sua conta, use Minha conta”).

| Ação | Passo no diálogo (§3.5) | Consequência mostrada acima do botão (D56) |
|---|---|---|
| Corrigir dados | nome e e-mail; botão “Salvar correção” (envia só o que mudou) | — |
| Trocar perfil | `<select>` de perfis `assignable`; botão “Trocar perfil” | sempre: “As sessões de <nome> serão encerradas.” Toda troca de perfil encerra sessões (FR-047); a tela não compara permissões entre perfis (Constituição I) |
| Bloquear | motivo obrigatório (`<select>` com os quatro motivos); botão “Bloquear” | “As sessões serão encerradas e a pessoa não poderá entrar até ser desbloqueada.” |
| Desbloquear | **sem passo**: escolher envia (como na B4, sem confirmação) | — |
| Desativar | motivo obrigatório; botão “Desativar” | “As sessões serão encerradas. O e-mail continua reservado; para voltar, reative a conta.” |
| Reativar | senha provisória nova + confirmação; botão “Reativar” | — (o formulário já é explícito) |
| Redefinir senha | senha provisória nova + confirmação; botão “Redefinir senha” | “As sessões serão encerradas e a pessoa vai trocar a senha no próximo acesso.” |
| Encerrar sessões | só a consequência; botão “Encerrar sessões” | “Todas as sessões de <nome> serão encerradas. A pessoa precisará entrar de novo.” |

A confirmação é o próprio passo (decisão do mantenedor, 2026-12-20): o diálogo é modal, o
título nomeia ação e pessoa (“Bloquear Ana Souza”) e a consequência fica entre o campo e o
botão; um clique envia, sem segundo diálogo empilhado.

Sucesso: aviso (Toast, `role="status"`), diálogo fechado e detalhe atualizado com a resposta.

### 3.4 Erros das telas de contas

| Resposta | Comportamento |
|---|---|
| 400 `INPUT_INVALID` | erros por campo (chaves de `errors`); campos de senha limpos |
| 409 `CONTA_EMAIL_JA_CADASTRADO` | erro no campo e-mail: “Já existe uma conta com este e-mail nesta empresa (inclusive desativada).” |
| 409 `CONTA_ULTIMO_ADMINISTRADOR` | “A empresa precisa de ao menos um administrador ativo.” |
| 409 `CONTA_SITUACAO_JA_APLICADA`, `CONTA_DESATIVADA`, `CONTA_ALTERACAO_CONCORRENTE`, `CONTA_PRIMEIRO_ACESSO_CONCLUIDO` | mensagem da categoria (“A conta mudou desde que a tela foi carregada.” e afins) e detalhe recarregado |
| 422 `CONTA_*` | mensagem da regra (“Esta ação não é permitida para a conta de suporte.”, “Você não pode atribuir um perfil com permissões que você não tem.”...) |
| 404 `CONTA_NAO_ENCONTRADA` | “Conta não encontrada” com link para a lista |
| 403 `TENANT_ACCESS_DENIED` | estado “Sem permissão” no `<main>` (lista) ou aviso na ação; não abre diálogo |
| 429 `RATE_LIMITED` | “Muitas ações em pouco tempo. Tente novamente em cerca de N minuto(s).” (de `Retry-After`), sem reenvio automático |
| 503 / rede | mensagem de indisponibilidade com referência copiável e “Tentar de novo” (manual) |
| 401, 403 `PASSWORD_CHANGE_REQUIRED`, 409 `TENANT_UNAVAILABLE` | tratados pelo provedor de sessão (nova entrada, troca obrigatória, empresa indisponível) |

Mutação nunca é repetida automaticamente; gravação não enviada segue a regra da 001
(`ErroGravacaoNaoEnviada`).

Dentro do diálogo de ações (§3.5), o erro aparece num alerta (`role="alert"`) no topo do
passo, e o diálogo continua aberto, salvo onde a tabela abaixo diz outra coisa:

| Resposta | No diálogo |
|---|---|
| 400, 409 `CONTA_EMAIL_JA_CADASTRADO` | erro no campo, sem alerta geral; continua no passo |
| 409 da categoria “a conta mudou” (situação já aplicada, desativada, alteração concorrente, primeiro acesso concluído) | o detalhe é relido e o diálogo **volta ao passo 1** com a mensagem e as `availableActions` novas (o que não vale mais some da lista) |
| 409 `CONTA_ULTIMO_ADMINISTRADOR`, 422 `CONTA_*`, 403 `TENANT_ACCESS_DENIED` | mensagem no passo; “Voltar” leva a outra ação |
| 404 `CONTA_NAO_ENCONTRADA` | lista: “Conta não encontrada.” no passo e a lista relida; detalhe: a tela passa a “Conta não encontrada” (o diálogo fecha junto) |
| 429 `RATE_LIMITED` | mensagem com o prazo; o botão da ação fica desabilitado até o prazo; sem reenvio |
| 503 / rede | mensagem de indisponibilidade com referência e “Tentar de novo”, que reenvia o mesmo comando (manual) |
| 401, 403 `PASSWORD_CHANGE_REQUIRED`, 409 `TENANT_UNAVAILABLE` | o provedor de sessão troca a tela; o diálogo fecha junto |

### 3.5 Diálogo de ações (B6)

Origem: roteiro manual da T358 (passos B e C), em que a mesma ação era escolhida duas vezes com
uma navegação no meio. Vale para a lista e para o detalhe.

- **Componente**: `<dialog>` nativo aberto com `showModal()` (D56, o mesmo padrão do diálogo de
  nova entrada da 001 e do antigo `DialogoConfirmacao`), estilizado com os tokens; sem
  dependência nova e sem JS de terceiros. No kit (ADR 0009, só visual) fica um `Dialogo`
  genérico (título, botão fechar, corpo, foco, tela cheia no celular) que substitui o
  `DialogoConfirmacao`, sem outro uso; os passos e as regras ficam em `screens/accounts`.
  `MenuAcoes` (Base UI Menu) sai do kit; o Base UI continua na L5 só com o Toast.
- **Passo 1, “Ações da conta de <nome>”**: um botão por ação de `availableActions`, na ordem
  do servidor, com o rótulo da ação. Na lista, o diálogo abre na hora e consulta
  `GET /accounts/{id}`: “Carregando ações…” (`role="status"`); falha → mensagem de §3.4 com
  “Tentar de novo”; lista vazia → “Nenhuma ação disponível para esta conta.” No detalhe, usa o
  detalhe já carregado.
- **Passo 2, a ação**: título com a ação e a pessoa (“Bloquear Ana Souza”, “Trocar o perfil de
  Ana Souza”, “Redefinir a senha de Ana Souza”, “Encerrar as sessões de Ana Souza”), campos da tabela
  de §3.3, consequência e os botões “Voltar” (ao passo 1, campos descartados) e o da ação.
  Desbloquear não tem passo 2: escolher envia.
- **Fechar**: botão “Fechar” (ícone ×, nome acessível “Fechar”) no cabeçalho em todos os passos
  e Esc; fechar descarta o que foi digitado. Com envio em andamento: “Enviando…”, botões, Esc e
  “Fechar” desabilitados até a resposta.
- **Foco**: ao abrir, no “Fechar” do passo 1 (nada é enviado por um Enter acidental, já que
  Desbloquear envia direto); no passo 2, no primeiro campo, ou em “Voltar” quando não há campo
  (encerrar sessões); de volta ao passo 1, no botão da ação de onde se voltou. Ao fechar
  (Esc, “Fechar” ou sucesso), o foco volta ao botão “Ações” que abriu o diálogo; se ele não
  existe mais (a conta saiu da lista filtrada depois da ação), vai ao título da tela.
- **Sucesso**: aviso Toast, diálogo fechado, detalhe gravado com a resposta e listas
  invalidadas (D53 §5); a tela não muda de rota.
- **Celular** (abaixo de `md`, < 768 px): o diálogo ocupa a tela inteira (sem margem nem
  cantos), com o cabeçalho (título e “Fechar”) no topo e o corpo rolando por dentro; nenhuma
  rolagem horizontal a 320 px. De `md` para cima: cartão centralizado (`max-w-md`), altura
  máxima de 85% da janela com rolagem interna, fundo `sobreposicao`.
- **Largura e estado**: um único diálogo por tela, montado acima das variantes da lista
  (D68); trocar a largura com o diálogo aberto preserva o passo e os campos.
- **Própria conta**: a lista não mostra “Ações” na linha da conta da sessão (como o detalhe).

## 4. Senha provisória e troca da própria senha

- **Entrada recusada** (revisão da 001 §3, T367, decisão do mantenedor de 2026-12-20): 401
  `AUTH_INVALID` mostra “Email ou senha inválidos. Se o problema continuar, fale com o
  administrador da sua empresa.”, a mesma mensagem para senha errada, conta inexistente,
  bloqueada ou desativada (FR-005: o motivo continua oculto), na entrada e na nova entrada.

- **Troca obrigatória** (`/trocar-senha`, estado `trocaSenhaObrigatoria`, D72): sem casca e
  sem dados além do nome da empresa e da conta. Campos: senha atual (a provisória), nova,
  confirmação; regras visíveis; “Sair”. Sucesso → `/contexto` sem nova entrada. Vale em todas
  as abas da conta (403 `PASSWORD_CHANGE_REQUIRED` leva ao mesmo estado).
- **Provisória vencida** com sessão aberta (`provisionalExpired`): só “Sua senha provisória
  venceu. Peça uma nova senha ao administrador da empresa.” e “Sair”.
- **Login com provisória vencida** (401 `AUTH_PASSWORD_EXPIRED`): na entrada e no diálogo de
  nova entrada, “Sua senha provisória venceu. Peça uma nova senha ao administrador da empresa.”
- **Trocar minha senha** (`/minha-conta/senha`): mesmos campos; sucesso → aviso “Senha
  trocada. As outras sessões foram encerradas.” e permanece logado. 422
  `CONTA_SENHA_ATUAL_INCORRETA` → erro no campo senha atual (“Senha atual incorreta.”), sem
  detalhe; 422 `CONTA_SENHA_IGUAL_ATUAL` → erro no campo nova; bloqueio temporário
  resultante → 401 na próxima operação → nova entrada (regra da 001).
- **Minha conta** (`/minha-conta`): nome editável com “Salvar” (sucesso atualiza o cabeçalho);
  e-mail como texto, sem campo.

## 5. Tema (D67)

- Telas sem sessão (carregando, indisponível, entrada, saída por outra aba): seguem o sistema,
  sem seletor.
- Autenticado: tema da conta aplicado antes da casca aparecer; a troca acontece com a tela de
  carregamento à vista. “Sistema” acompanha mudanças do sistema com a página aberta.
- Troca pelo seletor: aplica na hora; falha ao salvar → volta ao anterior e mostra “Não foi
  possível salvar o tema. Tente de novo.” (`role="alert"`). Outras abas passam ao novo tema
  na próxima revalidação.
- Todas as cores vêm dos tokens; contraste AA nos dois temas para texto, bordas de campo,
  foco, erro, desabilitado, selos e diálogos.

## 6. Responsivo e acessibilidade (acréscimos à §7 da 001)

- 320 px a 1920 px sem rolagem horizontal do documento (tabela larga não existe: abaixo de
  `lg` vira cartões); zoom de 200% sem perda de conteúdo ou ação.
- Uma variante por vez na árvore de acessibilidade; trocar a largura preserva campos, filtros,
  página e diálogo aberto.
- Diálogo de ações (§3.5): modal nativo com `aria-labelledby` no título do passo, fundo inerte,
  Tab preso no diálogo, Esc fecha, foco inicial e de retorno como em §3.5; botão “Ações” com
  `aria-haspopup="dialog"`. Avisos: `role="status"` (sucesso) e `role="alert"` (falha).
- Selos não dependem só de cor (texto sempre presente).

## 7. Cenários E2E bloqueantes acrescentados (L5)

Contra a stack real (Playwright + axe), com o apoio de falhas da API (D69) onde indicado.
Todos com escuta de console falhando em violação de CSP.

1. **Criação ponta a ponta** (SC-010): administrador cria conta “Usuário”; em contexto
   anônimo separado, a pessoa entra, cai em `/trocar-senha`, troca e chega a “Meu acesso”
   (SC-018); a conta aparece na lista com senha definitiva e último acesso de hoje.
2. **Ações e sessões**: bloquear (com motivo), desbloquear, trocar perfil, redefinir senha,
   encerrar sessões, desativar e reativar; a aba da conta-alvo vai para nova entrada (ou
   recusa) na próxima operação. Desde a B6, a partir da lista e pelo diálogo, sem ir ao
   detalhe (a URL continua `/contas`).
3. **Permissões**: conta “Usuário” não vê “Contas”; `/contas` direto mostra “Sem permissão”.
4. **Própria conta e suporte**: o detalhe da própria conta não oferece ações; o da conta de
   suporte oferece só bloquear, desbloquear e desativar.
5. **Filtros no endereço**: busca, situação, perfil, último acesso, ordem e página; voltar e
   recarregar mantêm a visão; página inválida vira 1.
6. **Falhas simuladas** (FR-076): lista com 503 (“Tentar de novo” recupera), ação com 429
   (aviso com prazo) e ação com 409 (mensagem e detalhe recarregado).
7. **Tema** (SC-014): sistema escuro + conta “Claro”: nenhum quadro autenticado escuro na
   recarga; troca pelo seletor; falha simulada no `PUT /me/theme` volta ao anterior com aviso;
   axe nos dois temas em todas as telas.
8. **Responsivo** (SC-015): “Meu acesso”, “Contas”, detalhe, criação e “Minha conta” em 320 px
   e 1280 px: sem rolagem horizontal, mesmas informações e ações, cada nome acessível
   principal encontrado uma única vez; mudar a largura com filtro e texto digitado preserva o
   estado. Diálogo de ações aberto (B6): em tela cheia a 320 px sem rolagem horizontal, a
   640 px com `deviceScaleFactor: 2`, e axe nos dois esquemas.
9. **Troca da própria senha**: sucesso mantém a aba e encerra outra sessão da mesma conta;
   senha atual errada mostra o erro no campo.
10. **Regressão** (SC-020): os cenários E2E da L3 e da L4 continuam passando, com o
    preparo de acesso ajustado (perfil `administrador` e troca da provisória).
