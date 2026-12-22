# Research: Documentação de entrada e preparação da publicação aberta

**Data**: 2026-12-21 | **Spec**: [spec.md](spec.md) | **Plano**: [plan.md](plan.md)

Nenhum item do Technical Context ficou como NEEDS CLARIFICATION. As decisões abaixo resolvem o que
a spec deixou para o plano e o que a leitura do repositório revelou.

## R1. Porta de entrada: README curto, detalhe em `docs/`

- **Decision**: o README da raiz tem no máximo ~140 linhas, nesta ordem: título e frase do que é,
  badges estáticos e linha de stack;
  imagem de destaque com link para o mapa completo; "Para quem serve"; "O que vem pronto";
  "Engenharia e qualidade" (revisão de 2026-12-21: README também como portfólio); "O que não vem"; "Comece aqui"
  (trilha de 5 passos, cada um com 2–3 linhas e link); "Documentação" (tabela curta apontando para
  `docs/README.md` e os guias principais); "Licença, segurança e manutenção". Sem tabelas de
  variáveis, comandos longos ou histórico de incrementos.
- **Rationale**: o GitHub mostra o README da raiz abaixo da lista de arquivos; quem chega decide em
  segundos. O conteúdo atual é referência técnica, não entrada (SC-002 pede um terço do tamanho).
- **Alternatives considered**: manter o README e só acrescentar um sumário no topo (continua
  grande demais e mistura públicos); site de documentação (ferramenta nova, Constituição X).

## R2. Onde ficam os documentos novos

- **Decision**: arquivos direto em `docs/`, com uma única pasta nova `docs/assets/` para o
  diagrama de destaque (fonte `.mmd` e `.svg`). `docs/README.md` é o índice (o GitHub o exibe ao
  abrir a pasta). `docs/operacao/README.md` é a visão geral de publicação. O conteúdo técnico que
  sai do README vai para `docs/referencia-tecnica.md` (seções: identidades do PostgreSQL,
  host operacional, sessão/HTTPS/chaves, interface web, módulos no backend, dados pessoais,
  qualidade e CI) e `docs/historico-incrementos.md` (roteiro L1–L5 e "o que a fundação não
  entrega" em detalhe).
- **Rationale**: poucos níveis facilitam links e leitura no GitHub; a regra de pastas em inglês
  (`verificar:pastas`) só cobre `frontend/`, mas a Constituição IX pede pastas físicas em inglês,
  então a pasta nova é `assets`. As pastas existentes `docs/operacao`, `docs/notas` e `docs/adr`
  continuam como estão (renomear quebraria links das specs).
- **Alternatives considered**: subpastas por público (`docs/guias`, `docs/referencia`): mais
  links relativos a manter e nomes em português para pastas novas; espalhar a referência técnica
  em vários arquivos pequenos: mais arquivos sem ganho de leitura.

## R3. Mapa arquitetural: Mermaid como fonte, SVG de destaque gerado

- **Decision**: `docs/arquitetura.md` traz quatro visões em blocos Mermaid desenhados pelo GitHub:
  (1) contexto — empresas, uma instalação por empresa, serviços externos (registro de imagens,
  armazenamento de cópias, aviso de falhas, DNS/HTTPS); (2) serviços de uma instalação —
  `postgres`, `api` (serve a interface), `agendador` e os perfis pontuais `migrations` e
  `operations`, com as identidades do banco; (3) camadas e módulos do backend — `App.Api`,
  `App.Composition`, `Platform.Modules`, `Platform.Application`, `Platform.Domain`,
  `Platform.Infrastructure`, `Platform.Operations` e a base compartilhada, com o sentido das
  dependências; (4) frontend — `src/app`, `src/session`, `src/api`, `src/screens`,
  `src/components/ui` e `src/components/icons`. A imagem de destaque é um quinto diagrama
  simplificado em `docs/assets/arquitetura-destaque.mmd`, convertido para
  `docs/assets/arquitetura-destaque.svg` com `npx -y @mermaid-js/mermaid-cli@<versão exata> -i ...
  -o ... -b white`; o comando com a versão usada fica na seção "Regenerar a imagem" de
  `arquitetura.md`.
- **Rationale**: Mermaid fica versionado como texto e é desenhado pelo GitHub sem ferramenta; a
  imagem garante um destaque legível no topo do README (bloco Mermaid grande no README empurra o
  texto para baixo). Fundo branco evita imagem ilegível no tema escuro do GitHub.
- **Alternatives considered**: `mermaid-cli` em `devDependencies` (dependência nova para uso raro,
  Constituição X); SVG desenhado à mão (difícil de manter alinhado com a fonte); imagem PNG
  (não escala, diff ilegível).

## R4. Valores reais de homologação: lista de busca fora do repositório

- **Decision**: a checklist manda buscar, na cópia, cada valor real de homologação (nomes de
  aplicação, bancos, logins, buckets, domínios, IPs) a partir de uma lista que o mantenedor mantém
  fora do repositório (cofre); a lista nunca é versionada nem colada em PR. A lista é copiada do cofre e lida
  da área de transferência para uma variável da sessão, sem gravar em disco
  (`$valores = Get-Clipboard | Where-Object { $_ }`); a busca passa os valores como argumentos,
  `git grep -F -i -n ($valores | ForEach-Object { '-e'; $_ })`, na cópia e deve voltar vazia; ao
  fim, `Remove-Variable valores` e `Set-Clipboard -Value $null`. Também se busca por padrões genéricos (endereços IPv4 fora de faixas de documentação e
  loopback, e-mails fora de `example.invalid`/`exemplo.invalido`).
- **Rationale**: Constituição VI e regra "nunca versionar IP ou domínio real"; a verificação
  precisa dos valores, mas eles não podem entrar no repositório.
- **Alternatives considered**: confiar só no Gitleaks (não detecta nomes de bucket nem domínio);
  versionar a lista com hash (não resolve busca por substring).

## R5. Gitleaks na cópia sem histórico

- **Decision**: os dois fingerprints de `.gitleaksignore` citam commits do histórico privado e
  ficam inúteis na cópia; o roteiro os remove (com o comentário de triagem) e roda o Gitleaks em
  modo git sobre a cópia com a imagem já fixada por digest em `frontend-ci.yml`. A constante de
  teste que gerou os falsos-positivos já tem `gitleaks:allow` na linha atual, então o commit único
  não deve gerar achado; se gerar, a triagem segue a regra existente (fingerprint exato do novo
  commit num segundo commit da cópia, registrado no roteiro).
- **Rationale**: o `gitleaks-action` do Backend CI varre o histórico no push para `main`; um achado
  no primeiro push deixaria o repositório aberto vermelho e bloquearia a publicação de imagens.
- **Alternatives considered**: manter os fingerprints antigos (lixo que confunde quem lê);
  liberar por caminho (proibido pela política do `.gitleaksignore`).

## R6. Conferência de links e de comandos citados

- **Decision**: no aceite, um script descartável em Node (sem dependências, na pasta temporária do
  mantenedor, fora do repositório) percorre todos os `.md` versionados, resolve links relativos e
  âncoras (regra de âncora do GitHub: minúsculas, acentos mantidos, espaços viram `-`, pontuação
  removida) e lista os quebrados; resultado registrado no tasks.md. A existência de comandos,
  arquivos, scripts e variáveis citados no guia local é conferida por busca no repositório
  (`npm run` → `package.json`; caminhos → arquivo existe; variáveis → `infra/.env.example`).
- **Rationale**: SC-003 e SC-004 pedem 100% de links e comandos válidos sem execução; não há
  verificador de links no projeto e acrescentar um ao CI muda workflow (FR-024).
- **Alternatives considered**: `lychee`/`markdown-link-check` no CI (dependência e workflow
  novos); conferência só manual (não escala para centenas de links das specs).

## R7. Link para `Resumo.md` na constituição

- **Decision**: o arquivo nunca foi versionado; a frase vira texto sem link ("consolida o estudo
  inicial do mantenedor, que não faz parte do repositório") numa emenda PATCH da constituição
  (2.3.0 → 2.3.1, `Last Amended` atualizado), sem mudar nenhuma regra.
- **Rationale**: FR-021 exige links válidos; recriar o estudo fora do escopo e sem fonte.
- **Alternatives considered**: apontar para `docs/decisoes-stack.md` (altera o sentido histórico
  da frase); manter o link quebrado.

## R8. Guia de execução local

- **Decision**: `docs/execucao-local.md` passa a ser a fonte do caminho principal, adaptado do
  "Caminho SC-001" do quickstart da 001 (PowerShell, só a instalação A, imagens construídas
  localmente, 10 passos sem editar arquivos à mão), com nota de que PowerShell 7 roda em Windows,
  Linux e macOS. Caminhos alternativos em seções: stack de exploração com dados sintéticos
  (`preparar-acesso-local.ps1`, porta 8090), duas instalações A e B, API fora de containers,
  desenvolvimento do frontend, testes do backend e E2E. Fecha com "Problemas frequentes" (Docker
  parado, porta ocupada, variável obrigatória ausente, linha de `__EFMigrationsHistory`,
  `libgssapi_krb5`, senha recusada e bloqueio, cookies entre portas). O quickstart da 001 mantém
  o caminho como registro histórico, com uma nota apontando para o guia como versão vigente.
- **Rationale**: o caminho já foi validado na L4/L5 e não exige .NET nem Node; adaptar em vez de
  reescrever reduz o risco aceito na spec (revisão sem execução).
- **Alternatives considered**: usar só o roteiro do E2E como caminho principal (mais rápido, mas
  esconde as etapas que o adotante vai repetir na publicação); comandos em Bash e PowerShell
  lado a lado (dobra o texto a manter e o caminho Bash não foi validado; o mantenedor confirmou só
  PowerShell em 2026-12-21).

## R9. Decisões de stack e custo mensal

- **Decision**: `docs/decisoes-stack.md` tem uma tabela-resumo e uma seção por escolha com
  problema, escolha, alternativas, custo, benefício, quando reconsiderar e ADR: modelo
  single-tenant por deploy (ADR 0001), .NET/ASP.NET Core Minimal API, PostgreSQL + EF Core,
  sessão por cookie e Identity (ADR 0002), erros e validação (ADR 0003), interface servida pela
  API (ADR 0004), React + Vite + Tailwind e a stack de crescimento (ADR 0006), casca e módulos no
  frontend (ADR 0007), testes (xUnit v3 + Testcontainers, Vitest, Playwright + axe), Docker
  Compose e Dokploy em VPS (ADR 0008), cópias no R2, GHCR, aviso no Telegram e CI no GitHub
  Actions. A seção de custo traz um cenário de referência (uma VPS com N empresas, domínio,
  armazenamento de cópias, registro e CI) em faixas em US$ (moeda em que esses serviços cobram),
  com data, a partir de `docs/notas/capacidade-vps.md`, explicitando o que é gratuito no limite de
  uso e o que depende de contrato. Empresas entram só como exemplos de cada categoria (ex.:
  provedores de VPS), sem recomendação e sem preço por empresa; os serviços usados pelo projeto
  continuam nomeados como nas ADRs.
- **Rationale**: FR-008/FR-009; as ADRs já registram as razões, mas espalhadas e em linguagem de
  decisão técnica, não de custo e benefício.
- **Alternatives considered**: acrescentar a seção de custo em cada ADR (ADRs são registros
  imutáveis de decisão); preço exato por provedor (envelhece rápido; faixa datada basta); valores
  em R$ (o câmbio desatualiza mais rápido); citar o provedor da homologação com valores reais
  (revela o ambiente do mantenedor). Nomes de empresa envelhecem devagar; preço, rápido.

## R10. Modularização e guia de módulo

- **Decision**: `docs/modularizacao.md` explica monólito modular (Constituição I), limites entre
  módulos e contratos (II), base compartilhada de lista fechada (ADR 0009), composição em
  compilação no backend (ADR 0005, `App.Composition`) e no frontend (ADR 0007), validações de
  inicialização e códigos de erro, e quando extrair um módulo. O guia prático "Acrescentar um
  módulo de negócio" usa o módulo sintético de `backend/tests/Modules/` como exemplo, lista os
  passos (projetos, `IModulo`, permissões, rotas em `/api/v1/modules/<id>`, migrations do módulo
  quando houver dados, testes de arquitetura, telas no frontend) e marca o que a base ainda não
  tem (persistência própria de módulo e módulos no frontend entram com o primeiro módulo real).
- **Rationale**: FR-010; o adotante precisa saber o que já existe e o que ele vai inaugurar.
- **Alternatives considered**: criar um módulo de exemplo real (é código e sai do escopo).

## R11. Adoção pelo repositório modelo e fluxo SDD

- **Decision**: `docs/adocao.md` começa por "Use this template" (e por clone para quem não usa
  GitHub) e lista: o que ajustar (nome do produto e `CodigoAplicacao`, prefixo de imagens e
  cookies `bps-*` se quiser, títulos da interface, licença e autoria, README, valores dos exemplos
  de ambiente, segredos do GitHub para publicação de imagens), o que manter (constituição,
  instruções dos agentes, gates de CI, orçamento), o que fazer com as specs 001/002 (manter como
  referência ou arquivar) e como começar o primeiro módulo (link para modularização e SDD).
  `docs/fluxo-sdd.md` descreve as etapas `/speckit-specify` → `clarify` → `plan` → `tasks` →
  `analyze` → `implement` (e `converge`), o artefato de cada uma com o equivalente real na 001 ou
  na 002, a constituição, as ADRs, `.github/copilot-instructions.md` + `CLAUDE.md`,
  `.github/instructions/`, `.github/skills/` e a regra de fronteira (produto → Speckit; ajuste
  técnico → branch e PR), e como seguir sem agente (os templates de `.specify/templates/`).
- **Rationale**: FR-011–FR-013; a decisão de usar repositório modelo está nas Clarifications.
- **Alternatives considered**: um único guia "adoção + SDD" (mistura renomear arquivos com fluxo de
  especificação).

## R12. Registros históricos nas specs e referências a PRs e commits

- **Decision**: specs 001/002 e `docs/operacao/ensaios-restauracao.md` ficam como estão no
  conteúdo; cada `tasks.md`, `plan.md` e o registro de ensaios recebem no topo uma nota curta:
  "Registro do repositório de origem: PRs, commits e branches citados não existem nesta cópia;
  ficam como histórico do fluxo." Links clicáveis para PRs, commits ou o repositório privado (se
  houver) viram texto. Documentos de entrada (README, `docs/*.md` novos, `docs/operacao/README.md`)
  não citam PR, commit nem branch. Registros que identifiquem o ambiente do mantenedor já usam
  placeholders (`<appName-A>`); a busca do R4 confirma.
- **Rationale**: FR-018/FR-019 com o menor custo: a citação textual não quebra nada e preserva o
  valor de exemplo; reescrever centenas de registros apagaria a evidência do fluxo.
- **Alternatives considered**: remover todas as menções (trabalho grande, perde rastreabilidade
  do exemplo); manter sem nota (leitor procura PRs que não existem).
