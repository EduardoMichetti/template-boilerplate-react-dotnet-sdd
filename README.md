# Boilerplate Full-Stack SDD

Boilerplate full-stack orientado a especificação para produtos empresariais: **uma instalação e um banco PostgreSQL por cliente**, sem banco compartilhado entre clientes.

![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue) ![.NET](https://img.shields.io/badge/.NET-512BD4?logo=dotnet&logoColor=white) ![React](https://img.shields.io/badge/React-20232A?logo=react&logoColor=61DAFB) ![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?logo=typescript&logoColor=white) ![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white) ![Docker](https://img.shields.io/badge/Docker-2496ED?logo=docker&logoColor=white)

**Stack:** .NET (Minimal API, EF Core, Identity) · PostgreSQL · React, TypeScript e Vite · xUnit, Testcontainers, Vitest e Playwright · Docker Compose e Dokploy.

[![Duas instalações (empresas A e B), cada uma com a API que serve a interface e o próprio PostgreSQL, num servidor com painel de publicação; o CI publica imagens no registro só com os testes verdes, e o servidor envia cópias ao armazenamento externo e avisa falhas.](docs/assets/arquitetura-destaque.svg)](docs/arquitetura.md)

*Uma instalação por empresa, uma imagem para todas: a API serve a interface React, cada empresa tem o próprio banco e as próprias credenciais, e a publicação de uma versão é manual, empresa a empresa. [Mapa completo](docs/arquitetura.md) em quatro visões.*

## Para quem serve

- Quem constrói produtos empresariais B2B em que cada cliente precisa de dados e instalação isolados.
- Equipes que querem evoluir o produto por especificação (SDD), com agentes de código guiados por constituição, ADRs e instruções do repositório.
- Quem precisa de uma base pronta de acesso, interface e publicação para começar o primeiro módulo de negócio, sem refazer a fundação.

## O que vem pronto

- **Acesso e sessão:** cookie revogável, proteção contra CSRF, expiração por inatividade e por teto absoluto.
- **Administração de contas** pela interface, com perfis fixos (`administrador` e `usuario`) e senha provisória.
- **Interface web** em React servida pela própria API, com tema claro e escuro e layout responsivo.
- **Composição de módulos** em compilação, com um módulo sintético de exemplo.
- **Operação por CLI** para contas e limpeza de sessões, sem abrir o banco à mão.
- **Publicação por empresa**, cópias externas e restauração validada.
- **CI com gates** de build, testes, E2E, acessibilidade e varredura de segredos.
- **Fluxo SDD** com constituição, ADRs, specs completas como exemplo e instruções únicas para os agentes.

## Engenharia e qualidade

- **Pipeline:** o CI do backend barra build, formatação, testes e pacotes vulneráveis; o do frontend, formatação, lint, tipos, testes, orçamento de JavaScript, vulnerabilidades e E2E; as imagens só são publicadas com os dois CIs verdes. A publicação nas empresas é manual, empresa a empresa ([CI e publicação](docs/referencia-tecnica.md#qualidade-e-ci)).
- **Testes de verdade:** integração contra PostgreSQL real (Testcontainers) e E2E com verificação de acessibilidade (axe) contra a stack real ([execução local](docs/execucao-local.md#e2e)).
- **Arquitetura verificada:** camadas, módulos e base compartilhada conferidos por teste e por lint ([arquitetura](docs/arquitetura.md#visão-3--camadas-e-módulos-do-backend)).
- **Modularização em compilação**, com validação na inicialização ([modularização](docs/modularizacao.md)).
- **Segurança:** CSP sem `unsafe-inline`, nada no armazenamento do navegador, sessão revogável, menor privilégio no banco, varredura de segredos, dependências e ações fixadas ([sessão e chaves](docs/referencia-tecnica.md#sessão-https-e-chaves)).
- **Decisões registradas:** ADRs e a [constituição](.specify/memory/constitution.md), com custo e benefício de cada escolha ([decisões de stack](docs/decisoes-stack.md)).
- **SDD com agentes:** specs, planos e tarefas completos dos incrementos já entregues servem de exemplo ([fluxo SDD](docs/fluxo-sdd.md)).

## O que não vem

Cadastro público, recuperação de senha por e-mail, SSO e MFA, multi-tenant em banco compartilhado, módulos de negócio, ambiente de produção pronto e monitoramento externo. A lista completa está no [histórico de incrementos](docs/historico-incrementos.md#o-que-a-fundação-não-entrega).

## Comece aqui

1. **Rodar localmente.** Do clone à tela autenticada, com Docker e PowerShell. [Execução local](docs/execucao-local.md).
2. **Criar o seu produto.** Gere o seu repositório a partir deste modelo e ajuste nome, licença e textos. [Adoção](docs/adocao.md).
3. **Especificar pelo SDD.** Siga as etapas de especificação, plano e tarefas antes de codar. [Fluxo SDD](docs/fluxo-sdd.md).
4. **Publicar.** O que contratar e a ordem dos guias, até a empresa estar no ar. [Operação](docs/operacao/README.md).
5. **Seguir desenvolvendo.** Acrescente o primeiro módulo de negócio e evolua por specs. [Modularização](docs/modularizacao.md) e [fluxo SDD](docs/fluxo-sdd.md).

## Documentação

| Documento | Conteúdo |
| :--- | :--- |
| [Arquitetura](docs/arquitetura.md) | Quatro visões: contexto, serviços, backend e frontend. |
| [Decisões de stack](docs/decisoes-stack.md) | Por que cada escolha, custo, benefício e custo mensal de referência. |
| [Modularização](docs/modularizacao.md) | Limites entre módulos e guia para acrescentar um módulo. |
| [Referência técnica](docs/referencia-tecnica.md) | Banco, variáveis, host operacional, interface, sessão, dados pessoais e CI. |
| [Operação](docs/operacao/README.md) | Publicação, cópias, restauração e recuperação. |
| [ADRs](docs/README.md#arquitetura-e-decisões) e [constituição](.specify/memory/constitution.md) | Decisões registradas e regras do projeto. |

Índice completo em [docs/README.md](docs/README.md).

## Licença, segurança e manutenção

Licença [MIT](LICENSE). Vulnerabilidades: veja a [política de segurança](SECURITY.md). O projeto é mantido sem compromisso de aceitar contribuições.
