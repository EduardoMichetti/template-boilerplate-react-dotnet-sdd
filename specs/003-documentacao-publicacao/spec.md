# Feature Specification: Documentação de entrada e preparação da publicação aberta

**Feature Branch**: `003-documentacao-publicacao` (só documentação; fluxo Speckit; PR para `main` com aprovação do mantenedor)

**Created**: 2026-12-21

**Status**: Draft

**Input**: User description: "com o fechamento de todo desenvolvimento, pretendo agora na ultima fase
tornar este repositorio privado e criar um sem historico nenhum com o código atual para ficar
disponível no github. Antes disso queria deixar algumas documentações bem organizadas, um readme
tbem bem intuitivo (este readme fica em evidência no repositrio quando alguém acesso o github,
correto?) com um passo a passo de como o dev vai pegar este repo, usar o sdd, fazer o deploy,
colocar seu projeto online e seguir desenvolvendo. Não precisa estar tudo minuciosamente, avalie
isto, pode ter sessoes linkadas com mais detalhe. Também quero ter um mapa ou desenho
arquiteturial do projeto. Também um guia de como baixar este repo e rodar localmente. Ter algum
algum ponto do pq foi decidido cada stack por questões de custo e beneficio, as questões da
modularização proposta..."

**Governance**: [Constituição do projeto](../../.specify/memory/constitution.md).

**Base**: a fundação e a administração de contas descritas em
[001-fullstack-foundation](../001-fullstack-foundation/spec.md) e
[002-administracao-contas-interface](../002-administracao-contas-interface/spec.md), entregues na
`main` (L1–L5). Esta especificação não muda comportamento do sistema: organiza a documentação
existente para quem chega ao repositório e prepara a cópia aberta.

## Clarifications

### Session 2026-12-21

- Q: O README fica em evidência quando alguém acessa o repositório no GitHub? → A: Sim. O
  `README.md` da raiz é exibido logo abaixo da lista de arquivos na página inicial do repositório;
  por isso ele é a porta de entrada desta especificação (FR-001).
- Q: O que esta especificação cobre da criação do repositório aberto sem histórico? → A: Preparar
  e documentar. Entrega a documentação, uma checklist de pré-publicação e o roteiro da cópia sem
  histórico; a troca do repositório atual para privado e a criação do novo são feitas pelo
  mantenedor no GitHub, fora das tarefas (FR-016 a FR-019).
- Q: O que fazer com o histórico do SDD (specs 001/002, checkpoints, registros de ensaio e de
  homologação) na cópia aberta? → A: Manter como exemplo real do fluxo SDD, apontado pela
  documentação; só se removem ou neutralizam registros de operação específicos da homologação do
  mantenedor (FR-018).
- Q: Idioma da documentação aberta? → A: Só português do Brasil, coerente com a Constituição IX.
- Q: Formato do mapa arquitetural? → A: Os dois: diagramas em texto versionado que o GitHub
  desenha (fonte) e uma imagem de destaque no topo do README gerada a partir dessa fonte (FR-007).
- Q: Como o dev cria o próprio produto a partir do repositório aberto? → A: Pelo repositório
  modelo do GitHub ("Use this template"), que gera um repositório próprio sem histórico e sem
  vínculo de fork; o guia também traz o caminho por clone para quem não usa GitHub (FR-011,
  FR-017).
- Q: O repositório aberto tem arquivos de comunidade? → A: Só uma política de segurança curta
  (como reportar vulnerabilidade em privado); o README declara que o projeto é mantido sem
  compromisso de aceitar contribuições. Sem guia de contribuição nem modelos de issue (FR-023).
- Q: O que fazer com CodeQL e Dependency Review, fora pela decisão D3 (repositório privado sem
  GitHub Advanced Security), que ficam gratuitos em repositório público? → A: Nenhum workflow muda
  nesta especificação. O roteiro da cópia aberta registra que a condição da D3 deixa de valer e
  lista a ativação como passo opcional pós-publicação, com decisão registrada (FR-024).
- Q: Como conferir os critérios que pediam uma pessoa que nunca viu o projeto (README em 5
  minutos, execução local a partir de clone limpo)? → A: Por revisão de leitura, sem execução:
  revisão do texto, questionário de 5 perguntas respondido só com o README e conferência de que
  cada comando, arquivo e script citado no guia local existe no repositório, além dos links.
  Fica registrado que o guia local não é executado de ponta a ponta no aceite (SC-001, SC-003).
- Q: Quem aparece como autor no `LICENSE` da cópia aberta? → A: O mantenedor, como hoje (padrão
  do MIT: quem adota mantém o aviso original e acrescenta o próprio).
- Q: Como apresentar a estimativa de custo mensal? → A: Faixas em US$ por item, com data. Empresas
  aparecem só como exemplos de cada categoria (por exemplo, provedores de VPS), sem recomendação
  e sem preço por empresa. Os serviços de que o projeto depende (painel de publicação,
  armazenamento de cópias, registro de imagens, canal de aviso, CI) continuam nomeados como nas
  ADRs (FR-009).
- Q: Quem executa os passos locais do roteiro da cópia sem histórico? → A: O agente faz um ensaio
  no aceite: gera a cópia numa pasta temporária, faz o commit único e aplica a checklist,
  registrando o resultado. A lista de valores reais para a busca é colada pelo mantenedor só no
  terminal, sem ser gravada. O mantenedor refaz a geração final na hora de publicar (FR-017).
- Q: O guia local precisa de versão em Bash? → A: Não. Só PowerShell, com aviso de que o
  PowerShell 7 roda em Windows, Linux e macOS (FR-005).
- Q: O README também serve de portfólio do mantenedor; o que destacar além da porta de entrada?
  → A: Badges estáticos (licença e stack, sem versão nem status de CI), uma linha de stack e uma
  seção curta "Engenharia e qualidade" com as verificações por tipo, sem contagem de testes
  (pipeline com gates, testes contra PostgreSQL real e E2E com axe, arquitetura verificada por
  teste, modularização, segurança, SDD com agentes), cada item com link para o detalhe. O
  diagrama de destaque continua um mapa enxuto (tenant, Docker Compose por empresa, painel de
  publicação, CI → registro, módulos), com link para o mapa completo; a publicação nas empresas
  é apresentada como manual, empresa a empresa, sem vender deploy contínuo (FR-001, FR-007).

## User Scenarios & Testing *(mandatory)*

Atores:

- **Visitante**: pessoa que abre a página do repositório pela primeira vez e decide se o
  boilerplate serve para ela.
- **Dev adotante**: pessoa que vai usar o boilerplate para criar o próprio produto, rodar
  localmente, especificar funcionalidades pelo SDD, publicar e seguir desenvolvendo.
- **Mantenedor**: dono do repositório atual, que prepara a cópia aberta sem histórico.

### User Story 1 - Entender o boilerplate pela página inicial (Priority: P1)

O visitante abre o repositório no GitHub e, só lendo o README, entende o que o boilerplate é,
para quem serve, o que já vem pronto, o que não vem, qual é a arquitetura em uma imagem e qual é o
caminho do "clonar" até o "produto no ar", com links para o detalhe de cada etapa.

**Why this priority**: o README é a única página que todo visitante vê. Hoje ele tem 389 linhas
misturando histórico de incrementos, identidades de banco e comandos; quem chega não encontra o
caminho. Sem esta história as demais ficam escondidas.

**Independent Test**: na revisão de leitura, o revisor responde só com o README (sem abrir links)
a um questionário de 5 perguntas: o que é, qual modelo de implantação, o que já vem pronto, quais
são as etapas para colocar um produto no ar e onde está o detalhe de cada uma.

**Acceptance Scenarios**:

1. **Given** um visitante na página inicial do repositório, **When** ele lê a primeira tela do
   README, **Then** encontra em poucas linhas o que é o boilerplate, para quem serve e a imagem da
   arquitetura.
2. **Given** o README, **When** o visitante procura o caminho de adoção, **Then** encontra uma
   trilha numerada (rodar localmente → criar o próprio produto → especificar pelo SDD → publicar →
   seguir desenvolvendo), cada passo com resumo curto e link para o guia detalhado.
3. **Given** o README, **When** o visitante procura limites, **Then** encontra o que o
   boilerplate não entrega (por exemplo cadastro público, recuperação de senha por e-mail,
   multi-tenant em banco compartilhado) e a licença.
4. **Given** o README, **When** um avaliador técnico procura como o projeto garante qualidade,
   **Then** encontra a stack em uma linha e a seção "Engenharia e qualidade" com as verificações
   por tipo (pipeline, testes, arquitetura, modularização, segurança, SDD), cada uma com link para
   o detalhe.

---

### User Story 2 - Rodar localmente a partir de um clone limpo (Priority: P1)

O dev adotante clona o repositório numa máquina com os pré-requisitos e, seguindo um guia único
de execução local, sobe a aplicação, cria a primeira conta e entra pela interface, sem precisar
garimpar comandos espalhados por vários documentos.

**Why this priority**: é o primeiro contato prático; se falhar, o adotante desiste antes de
chegar ao SDD ou à publicação.

**Independent Test**: na revisão de leitura, o revisor percorre o guia local e confere que o
caminho principal está completo (do clone à entrada pela interface, sem depender de outro
documento) e que cada comando, arquivo, script e variável citado existe no repositório. O guia não
é executado de ponta a ponta no aceite.

**Acceptance Scenarios**:

1. **Given** uma máquina com os pré-requisitos listados no guia, **When** o dev segue o caminho
   principal, **Then** chega à interface autenticada com uma conta criada por ele.
2. **Given** o guia local, **When** o dev quer desenvolver o frontend ou depurar a API fora de
   containers, **Then** encontra os caminhos alternativos em seções separadas, sem misturá-los ao
   caminho principal.
3. **Given** um erro comum (porta ocupada, Docker parado, variável privada ausente), **When** o
   dev consulta o guia, **Then** encontra a causa provável e a correção numa seção de problemas
   frequentes.

---

### User Story 3 - Entender a arquitetura e as decisões (Priority: P2)

O dev adotante consulta um mapa da arquitetura (instalação por cliente, camadas do backend,
módulos, interface servida pela API, publicação) e um documento de decisões que explica, em
linguagem de custo e benefício, por que cada parte da stack e a modularização foram escolhidas e
quando faria sentido mudar.

**Why this priority**: decide se o boilerplate cabe no produto do adotante e evita que ele
desfaça decisões sem conhecer o motivo; depende do README existir para ser encontrado.

**Independent Test**: o dev lê o mapa e o documento de decisões e responde: por que um banco por
cliente, por que a API serve a interface, por que monólito modular, como um módulo novo entra e o
que custa cada escolha.

**Acceptance Scenarios**:

1. **Given** o mapa arquitetural, **When** o dev o lê, **Then** vê as visões de contexto
   (instalação por cliente e serviços externos), de containers (serviços da instalação), de
   camadas e módulos do backend e da organização do frontend, cada uma com legenda curta.
2. **Given** o documento de decisões, **When** o dev procura uma escolha de stack, **Then**
   encontra para cada uma: o problema, a escolha, as alternativas consideradas, custo e benefício,
   e o link para a ADR correspondente quando existir.
3. **Given** a seção de modularização, **When** o dev quer acrescentar um módulo de negócio,
   **Then** entende os limites (o que um módulo pode e não pode acessar, base compartilhada,
   composição em compilação) e é levado ao guia prático de criação de módulo.

---

### User Story 4 - Criar o próprio produto e evoluir pelo SDD (Priority: P2)

O dev adotante transforma o boilerplate no próprio produto (nome, identidade da instalação,
primeiro módulo) e passa a especificar funcionalidades pelo fluxo SDD, usando as specs 001 e 002
como exemplo do que cada etapa produz.

**Why this priority**: é o diferencial do repositório (base orientada a especificação); sem guia,
o adotante usa só o código e perde as regras e o fluxo.

**Independent Test**: o dev segue o guia do SDD e consegue dizer qual comando usar em cada etapa
(especificar, clarificar, planejar, gerar tarefas, implementar, analisar), o que cada uma produz,
onde ficam a constituição, as instruções dos agentes e as skills, e onde ver um exemplo real.

**Acceptance Scenarios**:

1. **Given** o guia do SDD, **When** o dev quer começar uma funcionalidade, **Then** encontra a
   sequência de etapas, o artefato produzido em cada uma e o link para o artefato equivalente da
   spec 001 ou 002.
2. **Given** o guia de adoção, **When** o dev cria o próprio produto, **Then** encontra o que
   renomear ou ajustar (nome do produto, identidade da instalação, módulos selecionados, licença e
   autoria) e o que manter (constituição, instruções, gates de qualidade).
3. **Given** o guia do SDD, **When** o dev usa um agente de código (Copilot ou Claude Code),
   **Then** sabe onde estão as instruções compartilhadas e as regras por tipo de arquivo.

---

### User Story 5 - Publicar e manter no ar (Priority: P3)

O dev adotante segue uma visão geral de publicação que resume o caminho (preparar o servidor,
publicar a primeira empresa, HTTPS, cópias externas, restauração, atualizar versão, agendador) e
aponta para os guias de operação já existentes, com estimativa de custo e capacidade do servidor.

**Why this priority**: os guias detalhados de operação já existem e foram validados na
homologação; falta a porta de entrada e a ordem de leitura.

**Independent Test**: o dev lê a visão geral e responde em que ordem seguir os guias de operação,
o que precisa contratar (servidor, domínio, armazenamento externo de cópias, registro de imagens)
e quanto custa aproximadamente.

**Acceptance Scenarios**:

1. **Given** a visão geral de publicação, **When** o dev vai publicar pela primeira vez, **Then**
   encontra a lista do que contratar, a ordem dos guias e o critério de "no ar" (aplicação
   acessível por HTTPS, cópia externa feita e restauração ensaiada).
2. **Given** a visão geral, **When** o dev quer outra hospedagem que não a usada na homologação,
   **Then** encontra o que é específico daquela hospedagem e o que vale para qualquer uma.

---

### User Story 6 - Preparar a cópia aberta sem histórico (Priority: P3)

O mantenedor segue uma checklist de pré-publicação e um roteiro para gerar, a partir do estado
atual, uma cópia sem histórico pronta para o repositório aberto, sem segredo, sem dado real de
homologação e sem arquivo local indevido.

**Why this priority**: é o objetivo final declarado, mas só faz sentido depois que a documentação
estiver organizada; a execução no GitHub é do mantenedor.

**Independent Test**: o mantenedor segue o roteiro, gera a cópia num diretório separado e a
checklist passa inteira nessa cópia antes de qualquer envio ao GitHub.

**Acceptance Scenarios**:

1. **Given** a checklist, **When** o mantenedor a aplica à cópia, **Then** cada item tem uma forma
   objetiva de verificação (busca, varredura de segredos, lista de arquivos esperados).
2. **Given** o roteiro, **When** o mantenedor gera a cópia, **Then** ela tem um único commit
   inicial, contém só arquivos versionados do estado atual e nenhum arquivo ignorado.
3. **Given** a cópia aberta, **When** um visitante a navega, **Then** links internos da
   documentação funcionam e nenhum aponta para o repositório privado, branches ou PRs antigos de
   forma que quebre.

---

### Edge Cases

- Links da documentação que apontam para PRs, commits ou branches do repositório privado ficam
  quebrados na cópia sem histórico: devem ser removidos, trocados por texto ou por link para o
  arquivo na própria cópia.
- Registros de homologação e ensaio (horários, nomes de cópias, nomes de empresas de teste)
  podem identificar o ambiente do mantenedor: devem ficar genéricos ou ser removidos, mantendo o
  valor de exemplo.
- O adotante pode não usar a mesma hospedagem da homologação: a documentação separa o que é
  genérico do que é específico dela.
- O adotante pode não usar agente de código: o fluxo SDD deve continuar compreensível como
  sequência de documentos, mesmo que os comandos sejam dos agentes.
- Pré-requisitos com versão fixada mudam com o tempo: a documentação aponta para os arquivos que
  fixam a versão em vez de repetir números em vários lugares.
- A imagem de destaque da arquitetura pode ficar desatualizada: a fonte textual é a referência e
  o procedimento para regenerar a imagem fica documentado.
- Autoria e licença: o adotante precisa saber que pode trocar autoria e manter a licença do
  boilerplate conforme os termos dela.

## Requirements *(mandatory)*

### Functional Requirements

**Porta de entrada (README)**

- **FR-001**: O README da raiz DEVE ser a porta de entrada, curto e navegável, com nesta ordem:
  o que é, badges estáticos e linha de stack; imagem da arquitetura com link para o mapa
  completo; para quem serve; o que vem pronto; engenharia e qualidade (verificações por tipo,
  sem contagem); o que não vem; trilha de adoção numerada; mapa da documentação; licença,
  política de segurança e situação de manutenção (FR-023).
- **FR-002**: A trilha de adoção DEVE ter os passos rodar localmente, criar o próprio produto,
  especificar pelo SDD, publicar e seguir desenvolvendo, cada um com até poucas linhas de resumo
  e link para o guia detalhado.
- **FR-003**: O conteúdo técnico detalhado hoje no README (execução local passo a passo,
  identidades do banco, sessão e chaves, publicação, dados pessoais, qualidade e CI, histórico de
  incrementos) DEVE ser movido para guias específicos, sem perda de informação, e o README DEVE
  apontar para eles.
- **FR-004**: O README NÃO DEVE repetir números de versão de ferramentas; DEVE apontar para os
  arquivos que os fixam.

**Guias detalhados**

- **FR-005**: DEVE existir um guia de execução local, só em PowerShell (com aviso de que o
  PowerShell 7 roda em Windows, Linux e macOS), com caminho principal (clonar, configurar
  variáveis privadas a partir dos exemplos, subir banco e migrations, criar a primeira conta,
  subir a aplicação, entrar pela interface), caminhos alternativos em seções próprias
  (desenvolvimento do frontend, API fora de containers, E2E) e problemas frequentes.
- **FR-006**: DEVE existir um índice da documentação que agrupe os documentos por finalidade
  (começar, arquitetura e decisões, desenvolver, operar, referência e histórico) com uma linha
  sobre cada um.

**Arquitetura e decisões**

- **FR-007**: DEVE existir um mapa arquitetural com, no mínimo, as visões de contexto, de
  serviços da instalação, de camadas e módulos do backend e de organização do frontend, mantido
  como diagrama em texto versionado que o GitHub desenha; o README DEVE exibir uma imagem de
  destaque gerada a partir dessa fonte, com o procedimento de regeneração documentado.
- **FR-008**: DEVE existir um documento de decisões de stack com, para cada escolha relevante
  (modelo de implantação, backend, banco, interface servida pela API, frontend e bibliotecas de
  crescimento, autenticação por sessão, testes, contêineres e hospedagem, armazenamento de cópias,
  registro de imagens, CI): problema, escolha, alternativas consideradas, custo e benefício,
  quando reconsiderar e link para a ADR quando existir.
- **FR-009**: O documento de decisões DEVE trazer uma estimativa de custo mensal de operação para
  um cenário de referência, apoiada na nota de capacidade existente e marcada como estimativa
  datada: faixas em US$ por item; empresas só como exemplos de cada categoria, sem recomendação e
  sem preço por empresa.
- **FR-010**: DEVE existir uma explicação da modularização proposta: monólito modular, limites
  entre módulos, base compartilhada fechada, composição em compilação no backend e no frontend,
  e quando extrair um módulo; com guia prático de como acrescentar um módulo de negócio, apoiado
  no que o repositório já tem (módulo sintético de teste e ADRs 0005, 0007 e 0009).

**Adoção e SDD**

- **FR-011**: DEVE existir um guia de adoção para criar o próprio produto, começando pelo
  repositório modelo ("Use this template") e com o caminho alternativo por clone: o que renomear
  ou ajustar, o que manter, como escolher módulos e como começar o primeiro módulo de negócio.
- **FR-012**: DEVE existir um guia do fluxo SDD com as etapas, o comando e o artefato de cada
  uma, onde ficam constituição, ADRs, instruções dos agentes, regras por tipo de arquivo e
  skills, e links para os artefatos equivalentes das specs 001 e 002 como exemplo.
- **FR-013**: O guia do SDD DEVE explicar quando usar o fluxo de especificação (funcionalidade de
  produto) e quando usar branch e PR simples (ajuste técnico), conforme as instruções do
  repositório.

**Publicação**

- **FR-014**: DEVE existir uma visão geral de publicação que liste o que contratar, a ordem de
  leitura dos guias de operação existentes, o critério de "no ar" e a separação entre o que é
  específico da hospedagem usada na homologação e o que é genérico.
- **FR-015**: Os guias de operação existentes DEVEM continuar sendo a fonte do detalhe; a visão
  geral NÃO DEVE duplicar seus comandos.

**Cópia aberta**

- **FR-016**: DEVE existir uma checklist de pré-publicação verificável cobrindo: ausência de
  segredos (varredura), ausência de IP, domínio e nomes reais de homologação, ausência de dados
  pessoais reais, ausência de arquivos ignorados ou locais, links internos válidos, ausência de
  links que dependam do histórico ou do repositório privado, licença e autoria revisadas.
- **FR-017**: DEVE existir um roteiro para gerar a cópia sem histórico a partir do estado
  versionado atual, num diretório separado, com um único commit inicial, e para aplicar a
  checklist antes do envio; criar o repositório aberto, marcá-lo como repositório modelo e tornar
  o atual privado ficam como passos manuais do mantenedor no roteiro. No aceite, o roteiro local
  (gerar, commit único, checklist) DEVE ser ensaiado numa pasta temporária, com resultado
  registrado e sem gravar a lista de valores reais.
- **FR-018**: As specs 001 e 002 e os registros de ensaio DEVEM permanecer na cópia como exemplo
  do fluxo SDD; registros de operação que identifiquem o ambiente de homologação do mantenedor
  DEVEM ser generalizados ou removidos antes da cópia.
- **FR-019**: Referências a PRs, commits e branches do histórico privado nos documentos
  publicados DEVEM ser removidas ou reescritas de forma que façam sentido sem o histórico.

**Qualidade da documentação**

- **FR-020**: Toda a documentação nova ou reorganizada DEVE estar em português do Brasil, seguir
  a nomenclatura da Constituição IX e usar placeholders para valores de ambiente.
- **FR-021**: Todos os links relativos da documentação DEVEM resolver para arquivos ou âncoras
  existentes na cópia.
- **FR-022**: Instruções dos agentes (`copilot-instructions`, `CLAUDE.md`, skills) que apontem
  para seções movidas do README DEVEM ser atualizadas no mesmo conjunto de trabalho.

**Comunidade**

- **FR-023**: O repositório aberto DEVE ter uma política de segurança curta que diga como
  reportar vulnerabilidade em privado, e o README DEVE declarar que o projeto é mantido sem
  compromisso de aceitar contribuições. Guia de contribuição e modelos de issue ficam fora do
  escopo.
- **FR-024**: Nenhum workflow de CI muda nesta especificação. O roteiro da cópia aberta DEVE
  registrar que a condição da decisão D3 (repositório privado sem GitHub Advanced Security) deixa
  de valer no repositório público e listar a ativação de CodeQL e Dependency Review como passo
  opcional pós-publicação, que exige decisão registrada.

### Key Entities

- **README**: porta de entrada; resume e aponta.
- **Guia**: documento detalhado de uma etapa (local, adoção, SDD, publicação, módulo).
- **Mapa arquitetural**: conjunto de visões em diagrama textual e a imagem de destaque gerada.
- **Documento de decisões**: escolhas de stack e modularização com custo e benefício, ligado às
  ADRs.
- **Checklist de pré-publicação**: itens verificáveis aplicados à cópia antes do envio.
- **Cópia aberta**: estado versionado atual, sem histórico, pronto para o repositório público.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Na revisão de leitura, o questionário de 5 perguntas (o que é, modelo de
  implantação, o que vem pronto, ordem das etapas, onde está o detalhe) tem as 5 respostas
  encontradas só no README, cada uma apontada para o trecho que a responde.
- **SC-002**: A primeira tela do README (antes de rolar, em tela de notebook) mostra o que é o
  boilerplate e a imagem da arquitetura; o README inteiro tem no máximo 140 linhas (pouco mais de um terço das 389 atuais).
- **SC-003**: Na revisão de leitura, o caminho principal do guia local vai do clone à entrada
  pela interface sem remeter a outro documento, e 100% dos comandos, arquivos, scripts e
  variáveis citados nele existem no repositório (conferência registrada). Execução de ponta a
  ponta não faz parte do aceite.
- **SC-004**: 100% dos links relativos da documentação publicada resolvem, verificado por
  conferência automática ou manual registrada.
- **SC-005**: A checklist de pré-publicação passa inteira na cópia sem histórico, incluindo
  varredura de segredos sem achados não triados (achado triado por fingerprint exato, conforme a
  política do `.gitleaksignore`, fica registrado e conta como resolvido) e busca sem ocorrência de valores reais de homologação.
- **SC-006**: Toda escolha de stack listada no FR-008 tem custo, benefício e alternativa
  registrados, e toda ADR existente é referenciada a partir do documento de decisões ou do mapa.
- **SC-007**: Nenhuma informação técnica do README atual se perde: cada seção removida dele tem
  destino identificado num guia.

## Assumptions

- O público é de devs que leem português e conhecem o básico de web, contêineres e Git; não é
  objetivo ensinar React, .NET ou Docker.
- A documentação continua em Markdown no próprio repositório; não se adota site de documentação
  nem ferramenta nova (Constituição X). A imagem de destaque é gerada a partir do diagrama textual
  com ferramenta já disponível ou de uso pontual, sem dependência nova no projeto.
- A hospedagem e os serviços externos usados na homologação continuam sendo a referência
  documentada; outras hospedagens ficam como orientação geral.
- Os guias de operação de `docs/operacao/` já estão validados e só recebem ajustes de links e de
  generalização de registros.
- Os valores reais de homologação ficam fora do repositório (cofre do mantenedor), como já hoje.
- A licença atual (MIT) é mantida, com o mantenedor como autor do copyright.
- Mudança só de documentação dispensa build e testes de aplicação (instruções do repositório);
  a verificação é de links, varredura de segredos e revisão de leitura. Como o guia local não é
  executado no aceite, um comando que tenha mudado de comportamento sem mudar de nome pode passar;
  o risco é aceito porque os comandos vêm do README atual, validado na L5.
- A troca de visibilidade do repositório atual e a criação do repositório aberto são executadas
  pelo mantenedor, fora das tarefas desta especificação.
