# Decisões de stack

Por que o boilerplate usa cada peça da stack: o problema que ela resolve, as alternativas
avaliadas, o que ela custa, o que ela entrega e quando vale reconsiderar. No fim, uma estimativa
datada do custo mensal de operação. As versões concretas não aparecem aqui: ficam em
[global.json](../global.json), [Directory.Packages.props](../Directory.Packages.props),
[frontend/package.json](../frontend/package.json) e [frontend/.nvmrc](../frontend/.nvmrc).

- [Tabela-resumo](#tabela-resumo)
- [Modelo de implantação: uma instalação por empresa](#modelo-de-implantação-uma-instalação-por-empresa)
- [Backend: .NET e ASP.NET Core Minimal API](#backend-net-e-aspnet-core-minimal-api)
- [Banco: PostgreSQL e EF Core](#banco-postgresql-e-ef-core)
- [Autenticação: sessão por cookie e Identity](#autenticação-sessão-por-cookie-e-identity)
- [Erros e validação de entrada](#erros-e-validação-de-entrada)
- [Interface servida pela API](#interface-servida-pela-api)
- [Frontend: React, Vite, Tailwind e bibliotecas de crescimento](#frontend-react-vite-tailwind-e-bibliotecas-de-crescimento)
- [Casca e módulos no frontend](#casca-e-módulos-no-frontend)
- [Testes](#testes)
- [Contêineres e hospedagem: Docker Compose e Dokploy em VPS](#contêineres-e-hospedagem-docker-compose-e-dokploy-em-vps)
- [Armazenamento de cópias: Cloudflare R2](#armazenamento-de-cópias-cloudflare-r2)
- [Registro de imagens: GHCR](#registro-de-imagens-ghcr)
- [Aviso de falhas: Telegram](#aviso-de-falhas-telegram)
- [CI: GitHub Actions](#ci-github-actions)
- [Base compartilhada de lista fechada](#base-compartilhada-de-lista-fechada)
- [Custo mensal de referência](#custo-mensal-de-referência)

Escolhas que o projeto ainda não registrou em ADR dizem isso no campo **ADR**; nelas, as
alternativas vêm da constituição ou da pesquisa das specs, e o texto indica a origem.

## Tabela-resumo

| Escolha | Por quê, em uma linha | Custo principal | ADR |
| :--- | :--- | :--- | :--- |
| Uma instalação e um banco por empresa | Isolamento físico dos dados e ciclo de vida independente por empresa | Um processo .NET e um PostgreSQL por empresa; atualizar empresa a empresa | [0001](adr/0001-single-tenant-per-deploy.md) |
| .NET e ASP.NET Core Minimal API | Plataforma LTS tipada, com Identity, Data Protection e OpenAPI nativos | Migrar de LTS antes do fim do suporte | — (Constituição III) |
| PostgreSQL e EF Core | Banco aberto com roles e GRANTs finos e cópia nativa por banco | Disciplina de migrations com owner separado | — (Constituição III) |
| Sessão por cookie e Identity | Revogação na próxima operação, sem token no navegador | Sessões no banco e limpeza agendada; sem SSO pronto | [0002](adr/0002-sessoes-e-operacao-acesso-local.md) |
| Problem Details, `Resultado<T>` e FluentValidation | Erro com `code` estável e entrada validada antes do caso de uso | Uma dependência e um catálogo de códigos a manter | [0003](adr/0003-tratamento-de-erros-e-validacao.md) |
| Interface servida pela API | Mesma origem: sem CORS, cookies estritos e um bundle para todas as instalações | Mudança no frontend exige nova imagem da API | [0004](adr/0004-interface-servida-pela-api.md) |
| React, Vite, Tailwind e bibliotecas de crescimento | Um padrão único de consultas, formulários e componentes para todos os módulos | CSP e orçamento de JS restringem bibliotecas | [0006](adr/0006-stack-de-crescimento-do-frontend.md) |
| Casca e módulos no frontend | Telas de módulo com a mesma fronteira e composição do backend | Mecanismo a implementar no primeiro módulo real | [0007](adr/0007-casca-autenticada-e-modulos-no-frontend.md) |
| xUnit v3 + Testcontainers, Vitest, Playwright + axe | Testes contra PostgreSQL real e stack real, com acessibilidade | Docker obrigatório; CI mais longo | — (pesquisa da spec 001) |
| Docker Compose e Dokploy em VPS | Custo baixo e previsível, HTTPS automático, mesmo Compose local e publicado | Servidor único é ponto único de falha | [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) |
| Cópias no Cloudflare R2 | Cópia fora do servidor, sem código próprio de backup | Conta em terceiro; ensaio de restauração periódico | [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) |
| Imagens no GHCR | A imagem testada no CI é a publicada, sem build no servidor | Dependência do GitHub e cota de pacotes privados | [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) |
| Avisos no Telegram | Falha de cópia ou de limpeza chega ao mantenedor, sem SMTP | Não é monitoramento de disponibilidade | [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) |
| CI no GitHub Actions | Checks no PR e publicação só com os dois CIs verdes | Minutos em repositório privado; ações fixadas a manter | — (instruções do repositório) |
| Base compartilhada de lista fechada | Código comum sem regra de negócio, verificado no CI | Pasta nova na base exige mudar a ADR | [0009](adr/0009-base-compartilhada-fundacao-e-modulos.md) |

## Modelo de implantação: uma instalação por empresa

- **Problema**: atender empresas que exigem isolamento rigoroso de dados e autonomia operacional
  (cópia, restauração e atualização de uma sem afetar outra).
- **Escolha**: single-tenant por deploy. Cada empresa tem o próprio backend e o próprio PostgreSQL
  (1:1), sem catálogo central; a identidade da empresa vem da configuração e é conferida contra um
  marcador físico gravado no banco.
- **Alternativas consideradas**: multi-tenant compartilhado, com catálogo central e roteamento por
  cabeçalho ou subdomínio para bancos distintos; banco compartilhado com filtro por `TenantId` em
  cada consulta.
- **Custo**: um processo .NET e um PostgreSQL por empresa (cerca de 250–500 MB de RAM por
  instalação, conforme a [nota de capacidade](notas/capacidade-vps.md)); várias publicações para
  atualizar, uma por empresa; nada de consulta ou relatório entre empresas.
- **Benefício**: vazamento cruzado por falha de código fica impossível por construção; cópia e
  restauração são operações nativas do banco; o código não precisa de filtro global por tenant.
- **Quando reconsiderar**: muitos clientes pequenos, em que a RAM por instalação passa a dominar o
  custo; necessidade de indicadores entre clientes; cadastro self-service de novas empresas.
- **ADR**: [0001](adr/0001-single-tenant-per-deploy.md).

## Backend: .NET e ASP.NET Core Minimal API

- **Problema**: uma API HTTP tipada, de manutenção longa, com autenticação, proteção de dados e
  contrato OpenAPI sem montar tudo à mão.
- **Escolha**: .NET em versão LTS, ASP.NET Core com Minimal API e OpenAPI por
  `Microsoft.AspNetCore.OpenApi`; handlers enxutos que delegam a casos de uso.
- **Alternativas consideradas**: a stack é fixada pela [constituição](../.specify/memory/constitution.md)
  (princípio III); a comparação com outras plataformas não foi registrada em documento. Dentro do
  .NET, controllers MVC e Swashbuckle ficaram de fora em favor de Minimal API e do gerador nativo
  de OpenAPI.
- **Custo**: migrar para a LTS seguinte antes do fim do suporte (a constituição exige); memória por
  processo maior que a de runtimes mais leves, multiplicada pelo número de instalações.
- **Benefício**: Identity, cookies, antiforgery e Data Protection nativos; desempenho; tipagem
  forte de ponta a ponta; OpenAPI gerado do código e conferido contra o contrato versionado.
- **Quando reconsiderar**: equipe sem experiência em .NET ou exigência de um runtime específico pelo
  cliente.
- **ADR**: nenhuma; decisão da Constituição III.

## Banco: PostgreSQL e EF Core

- **Problema**: banco relacional sem licença por instalação, com controle de privilégio fino para
  separar migrations, runtime, operação e agendador.
- **Escolha**: PostgreSQL com EF Core e Npgsql; migrations versionadas, aplicadas só por um perfil
  próprio, com identidade owner; o runtime não tem DDL.
- **Alternativas consideradas**: a constituição fixa PostgreSQL e EF Core (princípio III); bancos com
  licença por instalação e acesso por SQL manual não foram adotados. Para os testes, SQLite e banco
  em memória ficaram de fora por não reproduzirem roles, GRANTs e `timestamptz` (ver [Testes](#testes)).
- **Custo**: cada migration passa por revisão de privilégios e por um passo de publicação próprio;
  consultas complexas exigem conferir o SQL gerado pelo EF.
- **Benefício**: sem licença; roles e GRANTs por tabela sustentam o menor privilégio
  ([identidades](referencia-tecnica.md#identidades-do-postgresql-por-instalação)); `pg_dump` dá a
  cópia por empresa sem ferramenta extra.
- **Quando reconsiderar**: carga analítica pesada que peça outro armazenamento, ou cliente que
  exija banco gerenciado de outro fornecedor.
- **ADR**: nenhuma; decisão da Constituição III. As regras de privilégio estão nas ADRs
  [0001](adr/0001-single-tenant-per-deploy.md) e [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md).

## Autenticação: sessão por cookie e Identity

- **Problema**: autenticar pessoas no navegador com revogação imediata (sair, trocar senha,
  desativar conta) e manter contas sem SQL manual.
- **Escolha**: cookies, antiforgery e Data Protection do ASP.NET Core com sessão gravada no banco
  (`ITicketStore`), expiração por inatividade e teto absoluto; ASP.NET Core Identity para senha e
  bloqueio; contas mantidas pela interface (perfil administrador) e pelo host operacional.
- **Alternativas consideradas**: JWT autossuficiente; cookie sem store; validação periódica de stamp;
  Redis ou provedor externo de identidade; painel administrativo próprio ou SQL manual para contas.
- **Custo**: tabela de sessões e limpeza semanal pelo agendador; API e interface na mesma origem;
  sem login único (SSO) pronto.
- **Benefício**: revogação vale na próxima operação; nada de token no armazenamento do navegador;
  política de senha, bloqueio e senha provisória já resolvidos.
- **Quando reconsiderar**: cliente que exija SSO/OIDC corporativo, ou consumo da API por aplicativos
  fora do navegador.
- **ADR**: [0002](adr/0002-sessoes-e-operacao-acesso-local.md).

## Erros e validação de entrada

- **Problema**: o cliente precisa distinguir regra de negócio, entrada inválida e falha inesperada
  sem depender de texto, e o suporte precisa localizar a requisição.
- **Escolha**: Problem Details com `code` estável e `traceId`; regra de negócio esperada como
  `Resultado<T>`; falha inesperada como exceção `Excecao*`; entrada validada por FluentValidation,
  sem banco nem relógio; desserialização rígida (campo desconhecido é erro).
- **Alternativas consideradas**: exceções para regra de negócio; códigos numéricos num catálogo
  único; validação nativa `AddValidation()` do .NET; desserialização permissiva.
- **Custo**: uma dependência (FluentValidation); catálogo de códigos a manter por módulo; contrato
  HTTP mais detalhado.
- **Benefício**: tratamento de erro por `code` no frontend; nenhum detalhe interno exposto; campo com
  nome errado não passa em silêncio; mensagens em pt-BR.
- **Quando reconsiderar**: se a validação nativa do .NET passar a cobrir regras condicionais e entre
  campos com mensagens em pt-BR.
- **ADR**: [0003](adr/0003-tratamento-de-erros-e-validacao.md).

## Interface servida pela API

- **Problema**: entregar a interface a cada instalação sem serviço extra, sem CORS e sem build por
  empresa.
- **Escolha**: o build do frontend vai dentro da imagem da API, que o serve na mesma origem; a
  configuração da empresa vem de `GET /api/v1/tenant` em runtime; nova versão detectada pela
  própria interface.
- **Alternativas consideradas**: Nginx ou serviço estático por instalação; CDN; empresa gravada em
  variável `VITE_*` ou em HTML gerado por instalação; nonce de CSP por requisição.
- **Custo**: mudança só de frontend também gera nova imagem e uma atualização por empresa; sem CDN
  na frente dos arquivos estáticos.
- **Benefício**: um serviço a menos por empresa; cookies estritos e CSP simples; o mesmo bundle
  para todas as instalações.
- **Quando reconsiderar**: tráfego estático alto ou distribuído que peça CDN, ou frontend com ciclo
  de publicação próprio.
- **ADR**: [0004](adr/0004-interface-servida-pela-api.md).

## Frontend: React, Vite, Tailwind e bibliotecas de crescimento

- **Problema**: módulos com listagens, cadastros e formulários, feitos por várias pessoas, sem que
  cada módulo escolha as próprias bibliotecas, sob CSP `style-src 'self'` e orçamento de JS inicial.
- **Escolha**: React, TypeScript estrito, Vite e Tailwind (Constituição III); React Router; TanStack
  Query sobre o `ClienteApi`; TanStack Form + Zod; Base UI por subpath para menu e avisos; tipos
  gerados do contrato OpenAPI; Vitest e Testing Library.
- **Alternativas consideradas**: Jest; Webpack e Module Federation; react-select e react-toastify
  (injetam `<style>`, bloqueado pela CSP); Radix Primitives (sem combobox); openapi-fetch (duplicaria
  o `ClienteApi`); seguir sem biblioteca de consultas.
- **Custo**: bibliotecas que injetam estilo em runtime ficam vetadas; o orçamento de JS inicial é
  verificado no CI; atualização de dependências é manual e auditada.
- **Benefício**: cache, carregamento, invalidação e formulários resolvidos uma vez para todos os
  módulos; componentes acessíveis; erros de contrato aparecem na compilação.
- **Quando reconsiderar**: necessidade de componente que nenhuma biblioteca compatível com a CSP
  ofereça, ou orçamento de JS estourado de forma recorrente.
- **ADR**: [0006](adr/0006-stack-de-crescimento-do-frontend.md).

## Casca e módulos no frontend

- **Problema**: dar às telas autenticadas uma estrutura comum e definir onde as telas de módulo
  vivem, sem acoplamento entre módulos pela interface.
- **Escolha**: casca da fundação (cabeçalho, navegação, conteúdo) envolvendo toda tela autenticada;
  um repositório por produto; módulos do frontend com o mesmo id e a mesma fronteira do backend,
  listados em `src/app/composicao.ts` e carregados sob demanda. O mecanismo de módulos entra com o
  primeiro módulo real. No backend, a composição em compilação é a da
  [ADR 0005](adr/0005-composicao-de-modulos.md).
- **Alternativas consideradas**: módulos só no backend com frontend único; um repositório por
  módulo; microfrontends com Module Federation; um módulo por tela ou entidade; rotas
  `/modulos/<id>/…`; menu montado pelo backend.
- **Custo**: o primeiro módulo de negócio implementa o mecanismo (manifesto, lista, verificações de
  importação); ids de rota raiz da fundação ficam reservados.
- **Benefício**: módulo omitido não entra no bundle; dependências entre módulos só pela parte
  pública declarada; navegação acessível herdada por todo módulo.
- **Quando reconsiderar**: módulos reutilizados por vários produtos com ciclo de versão próprio.
- **ADR**: [0007](adr/0007-casca-autenticada-e-modulos-no-frontend.md).

## Testes

- **Problema**: provar o comportamento contra o que roda de verdade (PostgreSQL com roles e GRANTs,
  interface servida pela API) e verificar acessibilidade sem depender só de revisão manual.
- **Escolha**: xUnit v3 sobre Microsoft.Testing.Platform, com Testcontainers subindo PostgreSQL real;
  Vitest e Testing Library no frontend, mockando só a fronteira HTTP; Playwright com axe contra a
  stack local.
- **Alternativas consideradas** (pesquisa da [spec 001](../specs/001-fullstack-foundation/research.md)):
  happy-dom no lugar de jsdom (menor fidelidade); Cypress (sem vantagem sobre o Playwright, que já
  traz Chromium e axe); Jest (ver [Frontend](#frontend-react-vite-tailwind-e-bibliotecas-de-crescimento)).
  Banco em memória para o backend não reproduz privilégios nem tipos do PostgreSQL.
- **Custo**: Docker obrigatório para os testes do backend e para o E2E; CI mais longo, sobretudo o
  E2E.
- **Benefício**: falhas de privilégio, migration e contrato aparecem nos testes, não na
  homologação; violações de acessibilidade quebram o CI.
- **Quando reconsiderar**: se o tempo de CI atrapalhar o fluxo, dividir suítes ou rodar o E2E em
  menos eventos.
- **ADR**: nenhuma; registrada na pesquisa da spec 001 e nas
  [instruções do repositório](../.github/copilot-instructions.md).

## Contêineres e hospedagem: Docker Compose e Dokploy em VPS

- **Problema**: publicar várias empresas com custo baixo, HTTPS, rede isolada por empresa e
  atualização empresa a empresa.
- **Escolha**: um projeto Docker Compose por empresa, publicado num painel Dokploy em VPS, com proxy
  Traefik, HTTPS por Let's Encrypt e *Isolated Deployments*; o arquivo publicado só usa imagens
  prontas, sem build no servidor.
- **Alternativas consideradas**: Compose lido do repositório Git pelo painel; serviço de banco
  gerenciado pelo painel; um Compose com várias empresas; build no servidor ou publicação automática
  pela API do painel. Plataformas gerenciadas e Kubernetes não foram avaliados em ADR.
- **Custo**: o servidor é ponto único de falha (a recuperação está documentada, mas há indisponibilidade);
  migrations e operação rodam por SSH, empresa a empresa; o mantenedor opera o painel.
- **Benefício**: custo mensal baixo e previsível; o mesmo Compose sobe localmente e na publicação;
  HTTPS automático; cada empresa isolada na rede.
- **Quando reconsiderar**: mais empresas do que cabem com folga num servidor (ver
  [capacidade](notas/capacidade-vps.md)), exigência de alta disponibilidade ou cliente que exija a
  própria nuvem.
- **ADR**: [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md).

## Armazenamento de cópias: Cloudflare R2

- **Problema**: cópias do banco de cada empresa fora do servidor, com retenção e restauração
  validadas.
- **Escolha**: backup nativo do Dokploy (`pg_dump` comprimido) para um bucket R2 privado por
  empresa, com token restrito ao bucket; rotinas diária, semanal e pré-atualização, mais regras de
  ciclo de vida no bucket; restauração num banco de preparo, conferida pelo marcador antes de
  promover.
- **Alternativas consideradas**: script próprio de `pg_dump` + `rclone`; cópia do volume (exige
  parar o container); restaurar direto no banco em uso. Outros armazenamentos compatíveis com S3
  servem ao mesmo desenho.
- **Custo**: conta num terceiro; um bucket, um token e um destino por empresa; ensaio de
  restauração periódico.
- **Benefício**: cópia sobrevive à perda do servidor; nenhum código de backup a manter; restaurar
  não aponta para o banco em uso.
- **Quando reconsiderar**: exigência de residência de dados numa região ou de cifragem própria do
  arquivo de cópia.
- **ADR**: [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) §6.

## Registro de imagens: GHCR

- **Problema**: levar ao servidor exatamente a imagem que passou no CI, sem compilar lá.
- **Escolha**: quatro imagens no GitHub Container Registry privado, com a mesma tag por commit e sem
  `latest`, publicadas só depois dos dois CIs verdes; o painel lê com um token só de leitura.
- **Alternativas consideradas**: compilar no servidor (caro em RAM e não reproduzível);
  `workflow_run` disparado pelos CIs (não prova todos os checks). Outros registros (Docker Hub,
  registro próprio) não foram avaliados em ADR.
- **Custo**: dependência do GitHub; token de leitura configurado no painel; imagens antigas ocupam a
  cota de pacotes privados.
- **Benefício**: login no registro com o token do próprio workflow, sem action nova; versão
  rastreável até o commit; atualização e volta por troca de tag.
- **Quando reconsiderar**: saída do GitHub, ou cota de armazenamento estourada.
- **ADR**: [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) §2.

## Aviso de falhas: Telegram

- **Problema**: o mantenedor precisa saber quando uma cópia ou a limpeza agendada de sessões falha.
- **Escolha**: bot do Telegram em chat privado; a notificação nativa do Dokploy cobre as cópias, e o
  próprio `Platform.Operations`, no papel de agendador, envia uma mensagem fixa quando a limpeza não
  termina com sucesso (sem pacote novo, sem dado pessoal).
- **Alternativas consideradas**: e-mail (exige SMTP); `curl` na imagem; serviço externo de
  notificação.
- **Custo**: bot e chat a configurar; cobre só falhas de cópia e de limpeza, não a disponibilidade
  da aplicação.
- **Benefício**: sem custo e sem dependência nova; nenhuma informação sensível na mensagem.
- **Quando reconsiderar**: produção com plantão, que pede monitoramento de disponibilidade e
  verificação de ausência de sinal (*dead man's switch*), já apontados na ADR como fora da decisão.
- **ADR**: [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) §8.

## CI: GitHub Actions

- **Problema**: impedir que código fora dos gates chegue à `main` e publicar imagens só a partir de
  código validado.
- **Escolha**: GitHub Actions com dois CIs por PR (backend e frontend: build, formatação, testes,
  imagens, auditoria de pacotes, gitleaks, E2E) e um workflow de publicação que os chama e só
  publica com os dois verdes; ações fixadas por SHA.
- **Alternativas consideradas**: `workflow_run` encadeado (rejeitado na ADR 0008); outras plataformas
  de CI não foram avaliadas em documento.
- **Custo**: minutos de execução em repositório privado; manter as ações fixadas por SHA; CodeQL e
  Dependency Review indisponíveis em repositório privado sem GitHub Advanced Security.
- **Benefício**: checks no próprio PR; imagem publicada é a testada; segredos e dependências
  vulneráveis barrados antes da mesclagem.
- **Quando reconsiderar**: saída do GitHub, ou consumo de minutos acima do incluído no plano.
- **ADR**: nenhuma própria; publicação na [0008](adr/0008-publicacao-e-recuperacao-no-dokploy.md) §2
  e regras em [pipeline-review.instructions.md](../.github/instructions/pipeline-review.instructions.md).

## Base compartilhada de lista fechada

- **Problema**: o código usado por todas as partes (resultado, relógio, identificadores, validação,
  kit visual) tende a virar uma pasta onde entra qualquer coisa, inclusive regra de negócio.
- **Escolha**: três categorias (base, fundação, módulo); a base é uma lista fechada de namespaces no
  backend e as pastas `ui` e `icons` no frontend, sem dependência da fundação nem de módulo,
  verificada por teste e lint no CI.
- **Alternativas consideradas**: projeto `Platform.Shared`; NetArchTest; só convenção, sem teste.
- **Custo**: namespace ou pasta nova na base exige mudar a ADR; código comum com regra de negócio
  vira módulo próprio, com dependência declarada.
- **Benefício**: a base não acumula regra nem acopla fundação e módulos; violação quebra o CI.
- **Quando reconsiderar**: se a lista fechada barrar com frequência um reuso técnico legítimo.
- **ADR**: [0009](adr/0009-base-compartilhada-fundacao-e-modulos.md).

## Custo mensal de referência

> **Estimativa datada de 2026-12-21.** Faixas aproximadas, em US$ (moeda em que esses serviços
> cobram), para orientar a decisão; preços, limites gratuitos e câmbio mudam. Confira na página de
> cada serviço antes de contratar.

**Cenário**: uma VPS com 10 a 15 empresas de uso baixo a moderado, no dimensionamento recomendado
pela [nota de capacidade](notas/capacidade-vps.md) (16 GB de RAM e 4 vCPU), um domínio com um
subdomínio por empresa, cópias externas diárias e semanais, imagens num registro privado, CI em
repositório privado e avisos de falha. Fora do cenário: produção com alta disponibilidade, segundo
servidor de reserva, monitoramento externo e o trabalho de quem opera.

| Item | Faixa mensal (US$) | Gratuito até | Depende de contrato |
| :--- | :--- | :--- | :--- |
| Servidor (VPS 16 GB / 4 vCPU) | 20–100 | — | Sim: preço promocional costuma exigir contrato longo, e a renovação sai mais cara. Exemplos de categoria: provedores de VPS como Hetzner, DigitalOcean, OVHcloud. |
| Painel e proxy (Dokploy, Traefik) | 0 | Sem limite, instalados no próprio servidor (software aberto) | Não |
| Certificados HTTPS (Let's Encrypt) | 0 | Sem custo; limites de emissão por domínio que um uso normal não atinge | Não |
| Domínio e DNS | 1–3 | DNS gratuito no registrador ou em serviços de DNS com plano gratuito | Registro anual do domínio |
| Armazenamento de cópias | 0–5 | No R2, faixa gratuita mensal de armazenamento (10 GB na data) e de operações, sem taxa de saída; cópias de bancos pequenos costumam caber nela. Exemplos de categoria: Cloudflare R2, Backblaze B2, Amazon S3. | Não; cobrança por uso acima da faixa |
| Registro de imagens (GHCR) | 0–5 | Dentro da cota de pacotes privados do plano da conta GitHub; imagens antigas acumulam, então apague as tags fora do ponto de recuperação | Plano da conta GitHub |
| CI (GitHub Actions) | 0–10 | Minutos mensais incluídos no plano da conta para repositório privado; ilimitado em repositório público | Plano da conta GitHub |
| Avisos (Telegram) | 0 | Bot sem custo | Não |
| **Total** | **~21–123** | | |

Com 10 a 15 empresas no servidor, o total fica em torno de US$ 2 a 12 por instalação por mês. O
item que mais pesa é o servidor; os demais tendem a ficar dentro das faixas gratuitas nesse porte.
A nota de capacidade estima que o mesmo servidor comporta até cerca de 20–25 empresas; os números
dela devem ser confirmados com `docker stats` depois das primeiras instalações reais.
