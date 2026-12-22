# Contrato: estrutura da documentação

**Spec**: [spec.md](../spec.md) | **Plano**: [plan.md](../plan.md) | **Research**: R1–R3, R8–R11

Define o que cada documento de entrada DEVE conter. A revisão de leitura confere este contrato
item a item. Conteúdo além do listado é permitido se servir à finalidade e não duplicar a fonte de
detalhe.

## Regras gerais

- pt-BR, Português Técnico (Constituição IX); termos de produto como no código.
- Valores de ambiente só como placeholder (`<url-do-repositório>`, `<IdTenant>`, `<dominio>`).
- Sem número de versão de ferramenta; link para `global.json`, `Directory.Packages.props`,
  `frontend/package.json`, `frontend/.nvmrc`.
- Sem citação de PR, commit ou branch do histórico.
- Cada documento abre com uma frase de finalidade e, quando longo, um sumário de seções.
- Links relativos; âncoras conferidas pelo verificador (R6).

## README.md (raiz) — FR-001–FR-004, FR-023

Ordem obrigatória; alvo ≤ 140 linhas (era 130; +10 para a seção de engenharia e qualidade,
decisão do mantenedor de 2026-12-21, README também como portfólio).

1. Título e uma frase: o que é (boilerplate full-stack orientado a especificação, uma instalação
   e um banco por cliente). Logo abaixo, **badges estáticos** (licença e stack: .NET, React,
   TypeScript, PostgreSQL, Docker; imagens estáticas do shields.io, sem consulta ao repositório),
   sem número de versão e sem status de CI, e uma **linha de
   stack** em texto (backend, banco, frontend, testes, contêineres e publicação), sem versões.
   Badges e linha de stack ocupam no máximo 3 linhas, para a imagem continuar na primeira tela
   (SC-002).
2. Imagem `docs/assets/arquitetura-destaque.svg` com texto alternativo descritivo, link para
   `docs/arquitetura.md` e legenda curta com o link "mapa completo" (quatro visões).
3. **Para quem serve**: 3–5 linhas (produtos empresariais B2B com cliente isolado; equipe que quer
   evoluir por especificação com agentes de código).
4. **O que vem pronto**: lista curta (acesso e sessão, administração de contas por perfil,
   interface servida pela API, tema e responsivo, composição de módulos, operação por CLI,
   publicação, cópias e restauração, CI com gates, fluxo SDD com constituição e instruções).
5. **Engenharia e qualidade**: 6–8 itens de uma linha, cada um com link para o documento de
   detalhe, descrevendo as verificações **por tipo, sem contagem** (números de testes envelhecem):
   pipeline com gates (o que cada CI barra e publicação de imagens só com os dois verdes; a
   publicação nas empresas é manual, empresa a empresa, sem vender como deploy contínuo); testes
   de integração contra PostgreSQL real e E2E com axe contra a stack real; arquitetura verificada
   por teste e lint (camadas, módulos, base compartilhada); modularização em compilação com
   validação na inicialização; segurança (CSP sem `unsafe-inline`, nada no armazenamento do
   navegador, sessão revogável, menor privilégio no banco, varredura de segredos, dependências e
   ações fixadas); SDD com agentes (constituição, ADRs, specs completas como exemplo, instruções
   únicas para os agentes).
6. **O que não vem**: lista curta (cadastro público, recuperação de senha por e-mail, SSO/MFA,
   multi-tenant em banco compartilhado, módulos de negócio, ambiente de produção pronto,
   monitoramento externo) com link para `docs/historico-incrementos.md`.
7. **Comece aqui**: trilha numerada de 5 passos — (1) rodar localmente → `docs/execucao-local.md`;
   (2) criar o seu produto → `docs/adocao.md`; (3) especificar pelo SDD → `docs/fluxo-sdd.md`;
   (4) publicar → `docs/operacao/README.md`; (5) seguir desenvolvendo → `docs/modularizacao.md`
   e `docs/fluxo-sdd.md`. Cada passo: 2–3 linhas e o link.
8. **Documentação**: tabela curta (arquitetura, decisões de stack, modularização, referência
   técnica, operação, ADRs, constituição) e link para `docs/README.md`.
9. **Licença, segurança e manutenção**: licença MIT (link `LICENSE`), `SECURITY.md`, frase de que
   o projeto é mantido sem compromisso de aceitar contribuições.

## SECURITY.md — FR-023

- Como reportar: canal privado do GitHub (Private vulnerability reporting / "Report a
  vulnerability" do repositório); nunca issue pública.
- O que incluir no relato (passos, impacto, versão/commit), sem dados reais.
- Expectativa: melhor esforço, sem prazo garantido; versão suportada = `main`.

## docs/README.md (índice) — FR-006

Grupos, cada documento com uma linha: **Começar** (execução local, adoção, fluxo SDD);
**Arquitetura e decisões** (arquitetura, decisões de stack, modularização, ADRs, constituição);
**Desenvolver** (referência técnica, instruções dos agentes e skills); **Operar** (visão geral de
publicação e guias de `operacao/`, nota de capacidade); **Referência e histórico** (specs 001 e
002, histórico de incrementos, preparação da cópia aberta).

## docs/execucao-local.md — FR-005, R8

1. Pré-requisitos (Git, Docker com Compose v2, PowerShell 7 em qualquer sistema ou Windows
   PowerShell 5.1; .NET e Node só para desenvolver, com link para os arquivos de versão).
2. Caminho principal em passos numerados (clonar → variáveis da sessão → arquivo privado a partir
   de `infra/.env.example` → imagens e banco → migration inicial → conta da interface → conferir
   → ativar e subir a API → entrar no navegador e trocar a senha provisória → encerrar), cada um
   com o "Esperado".
3. Caminhos alternativos, cada um em seção própria: stack de exploração com dados sintéticos;
   duas instalações (A e B); API fora de containers; desenvolvimento do frontend; testes do
   backend; E2E.
4. Problemas frequentes: sintoma → causa provável → correção.

## docs/arquitetura.md — FR-007, R3

1. Resumo do modelo (uma instalação e um banco por cliente, sem catálogo central, marcador físico
   do banco).
2. Visão 1 — contexto (Mermaid).
3. Visão 2 — serviços de uma instalação e identidades do banco (Mermaid).
4. Visão 3 — camadas e módulos do backend, sentido das dependências e base compartilhada (Mermaid).
5. Visão 4 — organização do frontend (Mermaid).
6. Cada visão com legenda de 2–5 linhas e links para as ADRs.
7. Regenerar a imagem de destaque: comando com versão exata do `mermaid-cli` e regra de atualizar
   `.mmd` e `.svg` juntos.

## docs/decisoes-stack.md — FR-008, FR-009, R9

1. Tabela-resumo: escolha, por quê em uma linha, custo principal, ADR.
2. Uma seção por escolha com: Problema · Escolha · Alternativas consideradas · Custo · Benefício ·
   Quando reconsiderar · ADR (quando existir).
3. Custo mensal de referência: cenário, itens (VPS, domínio, armazenamento de cópias, registro de
   imagens, CI, avisos), faixa em US$, o que é gratuito até qual limite, data da estimativa e
   link para `docs/notas/capacidade-vps.md`. Empresas só como exemplos de cada categoria, sem
   recomendação e sem preço por empresa.

## docs/modularizacao.md — FR-010, R10

1. Por que monólito modular e quando extrair (Constituição I; custo operacional).
2. Limites: o que um módulo pode referenciar e acessar; contratos; base compartilhada fechada.
3. Composição: backend (`App.Composition`, validação na inicialização e códigos de erro) e
   frontend (ADR 0007).
4. Guia "Acrescentar um módulo de negócio" em passos, com o módulo sintético como exemplo e o que
   a base ainda não oferece.

## docs/adocao.md — FR-011, R11

1. Criar o repositório: "Use this template" (e alternativa por clone com novo remoto).
2. Ajustar: lista com onde fica cada item.
3. Manter: constituição, instruções, gates, orçamento.
4. Specs de exemplo: manter como referência ou arquivar.
5. Primeiros passos: rodar local, primeira spec, primeiro módulo, publicar.

## docs/fluxo-sdd.md — FR-012, FR-013, R11

1. O que é o fluxo e quando usar (produto) × branch e PR simples (ajuste técnico).
2. Tabela de etapas: comando, entrada, artefato, exemplo real na 001/002.
3. Onde ficam: constituição, ADRs, instruções dos agentes (`copilot-instructions.md` +
   `CLAUDE.md`), regras por caminho (`.github/instructions/`), skills (`.github/skills/`).
4. Sem agente de código: usar os templates de `.specify/templates/` na mesma ordem.
5. Boas práticas do repositório: fases com checkpoint, aceite, validação incremental.

## docs/referencia-tecnica.md e docs/historico-incrementos.md — FR-003

Conteúdo movido do README conforme o [mapa](../data-model.md#3-mapa-readme-atual--destino), com
links ajustados ao novo caminho; sem perda de informação.

## docs/operacao/README.md — FR-014, FR-015

1. O que contratar (servidor, domínio, armazenamento de cópias, registro de imagens, canal de
   aviso) com link para a estimativa de custo.
2. Ordem de leitura: preparação do ambiente → publicação → cópias e recuperação → atualização.
3. Critério de "no ar": HTTPS respondendo, primeira cópia externa feita, restauração ensaiada.
4. Específico da hospedagem da homologação × válido para qualquer hospedagem.
5. Resumo do desenho de publicação (vindo do README atual), sem comandos.

## docs/preparacao-copia-aberta.md — FR-016–FR-019, FR-024

Transcreve o [contrato da checklist](checklist-pre-publicacao.md): roteiro, itens P01–P14 com
verificação e esperado, passos manuais do mantenedor e passos opcionais pós-publicação.
