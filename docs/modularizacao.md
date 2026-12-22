# Modularização

Como o boilerplate organiza o código em módulos: por que um monólito modular, o que um módulo pode
acessar, como ele entra no backend e no frontend, e o passo a passo para acrescentar um módulo de
negócio. A visão em diagrama está em [Arquitetura — visão 3](arquitetura.md#visão-3--camadas-e-módulos-do-backend).

- [Por que monólito modular e quando extrair](#por-que-monólito-modular-e-quando-extrair)
- [Limites](#limites)
- [Composição no backend](#composição-no-backend)
- [Composição no frontend](#composição-no-frontend)
- [Acrescentar um módulo de negócio](#acrescentar-um-módulo-de-negócio)

## Por que monólito modular e quando extrair

O backend é **um processo por instalação**, com os módulos rodando dentro dele e limites
explícitos entre eles ([Constituição I](../.specify/memory/constitution.md)). Cada empresa já tem
a própria instalação ([ADR 0001](adr/0001-single-tenant-per-deploy.md)); separar módulos em
serviços multiplicaria contêineres, publicações, cópias e monitoramento por empresa, sem ganho
para o porte previsto.

- **Hoje**: chamada em processo entre módulos, sempre por contrato declarado; composição decidida
  em compilação, por produto.
- **Extrair um módulo** para serviço próprio exige necessidade comprovada (escala, ciclo de
  publicação ou equipe independentes), ADR e avaliação do custo operacional. O custo não é só o
  servidor: cada serviço novo é mais uma imagem, um banco ou esquema a copiar e restaurar, um
  contrato REST com OpenAPI e mais um ponto de falha, tudo multiplicado pelo número de empresas.
- Os limites abaixo são o que torna a extração possível depois: módulo que só fala por contrato
  pode sair do processo sem que os consumidores mudem de fronteira.

## Limites

Três categorias de código ([ADR 0009](adr/0009-base-compartilhada-fundacao-e-modulos.md)):

| Categoria | O que é | Backend | Frontend |
| :--- | :--- | :--- | :--- |
| Base compartilhada | Biblioteca técnica, sem regra de negócio nem acesso a dados | `Platform.Domain.Results`, `.Time`, `.Identifiers` e `Platform.Application.Validation` (lista fechada) | `src/components/ui`, `src/components/icons` |
| Fundação | Acesso, sessão, contas, tenancy, composição | Demais `Platform.*`, `App.Api`, `App.Composition` | `src/api`, `src/session`, `src/app`, `src/screens` e os demais `src/components` |
| Módulo | Uma capacidade de negócio | `backend/src/Modules/<Modulo>` e `<Modulo>.Contracts` | `src/modules/<id-modulo>` (com o primeiro módulo real) |

O que um módulo pode referenciar e acessar:

- **Referências de projeto**: só `Platform.Modules`, `Platform.Application`, `Platform.Domain` e
  projetos `*.Contracts` de outros módulos. Nada de `Platform.Infrastructure`, `App.Api` ou da
  implementação de outro módulo. Verificado por
  [TestesArquiteturaModulos](../backend/tests/Platform.UnitTests/Architecture/TestesArquiteturaModulos.cs)
  em toda pasta `Modules/` de `backend/src` e `backend/tests`.
- **Dados de outro módulo**: só pelo contrato publicado dele, inclusive para consultas e
  relatórios; nunca tabela, entidade, repositório ou classe interna
  ([Constituição II](../.specify/memory/constitution.md)).
- **Contratos**: cada módulo publica no projeto `<Modulo>.Contracts` a declaração, as permissões,
  os contratos públicos (`<id>.<nome>`, com versão maior) e os tipos de resposta. Quem depende de
  outro módulo declara `DependenciaContrato` com a versão maior exigida.
- **Dependência tem uma direção**: se dois módulos precisarem um do outro, a fronteira está errada
  (`DEPENDENCIA_CICLICA`); as saídas estão na [ADR 0007 §2](adr/0007-casca-autenticada-e-modulos-no-frontend.md#2-fronteira-de-módulo-é-a-capacidade-de-negócio).
- **Base compartilhada fechada**: o módulo usa a base, mas não acrescenta nada a ela. Código comum a
  dois módulos com regra de negócio não é base: vira módulo próprio, com dependência declarada.
  Namespace ou pasta nova na base exige mudar a ADR 0009.

## Composição no backend

A L3 entrega o **mecanismo** ([ADR 0005](adr/0005-composicao-de-modulos.md), [operations.md §9](../specs/001-fullstack-foundation/contracts/operations.md#9-composição-de-módulos)); a base não tem módulos de negócio.

- **Incluir:** referencie os projetos do módulo em [App.Composition.csproj](../backend/src/App.Composition/App.Composition.csproj) e acrescente a instância à lista `ComposicaoModulos.Modulos`. **Omitir:** remova a instância e a referência. Não há ativação por configuração.
- A API e o host operacional validam a composição ao iniciar; qualquer erro encerra o processo com exit code não zero e só o código e os ids declarados: `MODULO_ID_INVALIDO` (fora de `^[a-z][a-z0-9-]{1,31}$`), `MODULO_ID_RESERVADO` (`foundation` e as rotas raiz da fundação, lista em `ValidadorComposicaoModulos.IdsReservados`), `MODULO_DUPLICADO`, `MODULO_DADOS_NAO_SUPORTADOS`, `PERMISSAO_PREFIXO_INVALIDO` (sem `<id>.`), `PERMISSAO_DUPLICADA`, `PERMISSAO_DESCRICAO_INVALIDA` (pt-BR, 1–200 caracteres), `CONTRATO_INVALIDO`, `CONTRATO_DUPLICADO`, `DEPENDENCIA_NAO_ATENDIDA` e `DEPENDENCIA_CICLICA`.
- Rotas do módulo ficam em `/api/v1/modules/<id-modulo>/…` ([operations §7](../specs/001-fullstack-foundation/contracts/operations.md#7-contrato-http-l3)), sob a mesma sessão, CSRF, instalação ativa e registro de uso da fundação; `ExigirPermissao(codigo)` vem do contrato `foundation.autorizacao` v1. Implementação de módulo só referencia `Platform.Modules`, `Platform.Application`, `Platform.Domain` e `*.Contracts` de outros módulos (testes de arquitetura).
- Permissões do módulo entram no catálogo efetivo com descrição; `/context` devolve `permissionDetails` na ordem do catálogo. Revogar código de módulo omitido continua possível (permissão inerte).
- Exemplo completo e variantes de distribuição: o módulo sintético em [backend/tests/Modules/](../backend/tests/Modules/) e a verificação de distribuição [infra/scripts/verificar-sc004.sh](../infra/scripts/verificar-sc004.sh) ([quickstart §11](../specs/001-fullstack-foundation/quickstart.md)).
- Erros de negócio de módulo seguem a [ADR 0003](adr/0003-tratamento-de-erros-e-validacao.md): código `<MODULO>_<REGRA>`, status 422, em Problem Details.
- As rotas de módulo ficam fora do OpenAPI servido pela instância, que é idêntico com e sem módulos; cada módulo descreve o próprio contrato em `contracts/openapi.json` do projeto `<Modulo>.Contracts`.

## Composição no frontend

Desenho fixado na [ADR 0007 §4](adr/0007-casca-autenticada-e-modulos-no-frontend.md#4-módulos-no-frontend-com-o-primeiro-módulo-de-negócio-real),
**implementado quando entrar o primeiro módulo de negócio real**. Hoje o frontend só tem a fundação
e a casca autenticada, que todo módulo vai herdar.

- Cada módulo ocupa `frontend/src/modules/<id-modulo>/`, com o **mesmo id** do backend:
  `manifesto.ts` (id, dependências, rotas carregadas sob demanda e itens de menu com a permissão de
  cada um), `publico.ts` (única porta de entrada para outros módulos) e as pastas internas
  `screens/`, `components/` e `api/`.
- Lista única em `frontend/src/app/composicao.ts`, espelho de `App.Composition`: incluir é criar a
  pasta e acrescentar o manifesto; omitir é remover. Módulo fora da lista não entra no build.
- Rotas em `/<id-modulo>/…`; as rotas de cada módulo viram um chunk próprio, fora do orçamento do
  JS inicial.
- Um módulo importa de outro só `@modules/<id>` (o `publico.ts`), e só se declarou a dependência.
- O item de menu aparece se a permissão declarada estiver em `permissions` de `/context`. Isso é
  apresentação, não decisão de acesso: a API continua respondendo 403.
- Chaves de consulta do TanStack Query começam pelo id do módulo
  ([ADR 0006](adr/0006-stack-de-crescimento-do-frontend.md)).
- Já existe no lint ([frontend/eslint.config.js](../frontend/eslint.config.js)) a regra que impede
  a fundação e a base de importarem módulos; as demais verificações (importações × dependências
  declaradas, ciclos, ids iguais aos do backend) entram com o mecanismo.

## Acrescentar um módulo de negócio

Passos para o primeiro módulo de um produto derivado. O exemplo é o módulo sintético de teste,
que prova o mecanismo sem regra de negócio: [Teste.ModuloSintetico](../backend/tests/Modules/Teste.ModuloSintetico/ModuloSintetico.cs)
e [Teste.ModuloSintetico.Contracts](../backend/tests/Modules/Teste.ModuloSintetico.Contracts/ContratoModuloSintetico.cs).
Ele fica em `backend/tests/` para não entrar na imagem distribuída; um módulo real fica em
`backend/src/Modules/`.

1. **Comece por uma spec.** Módulo de negócio é funcionalidade de produto e passa pelo fluxo de
   especificação ([Fluxo SDD](fluxo-sdd.md)): a spec define a capacidade, as permissões, o contrato
   HTTP e os testes de aceite.
2. **Defina a fronteira e o id.** Um módulo é uma capacidade de negócio, não uma tela nem uma
   entidade ([ADR 0007 §2](adr/0007-casca-autenticada-e-modulos-no-frontend.md#2-fronteira-de-módulo-é-a-capacidade-de-negócio)).
   O id segue `^[a-z][a-z0-9-]{1,31}$`, é o mesmo no backend, no frontend e na rota, e não pode
   estar em `ValidadorComposicaoModulos.IdsReservados`.
3. **Crie os dois projetos** em `backend/src/Modules/`: `<Modulo>.Contracts` (referencia
   `Platform.Modules` e, se precisar, `Platform.Domain`) e `<Modulo>` (referencia `Platform.Modules`
   e o próprio `.Contracts`; pode referenciar `Platform.Application`, `Platform.Domain` e
   `*.Contracts` de outros módulos). Acrescente-os a [backend/Boilerplate.slnx](../backend/Boilerplate.slnx).
   Pacotes novos entram em [Directory.Packages.props](../Directory.Packages.props) com justificativa
   aprovada (Constituição X). O repositório restaura com lockfile: gere o `packages.lock.json` de
   cada projeto com `dotnet restore` e versione-o junto.
4. **Declare o módulo no `.Contracts`**, como em `ContratoModuloSintetico`: uma `DeclaracaoModulo`
   com id, responsabilidade, `DadosGerenciados` vazio, contratos publicados, dependências (no mínimo
   `ContratoFundacaoAutorizacao`, para usar `ExigirPermissao`), permissões com prefixo `<id>.` e
   descrição em pt-BR e, opcionalmente, `InclusoesPerfil` para levar permissões ao perfil
   `usuario` (o `administrador` já recebe todo o catálogo). Ponha ali também os tipos de resposta e
   as constantes de rota e permissão.
5. **Implemente `IModulo`** no projeto `<Modulo>`: `Declaracao` devolve a declaração do contrato;
   `AdicionarServicos` registra os serviços do módulo nos dois hosts; `MapearRotas` mapeia as rotas
   relativas ao grupo `/api/v1/modules/<id>`, cada uma com `.ExigirPermissao(<permissão>)`. O grupo
   já aplica tenant, marcador, sessão, CSRF e instalação ativa.
6. **Escreva o contrato HTTP do módulo** em `<Modulo>.Contracts/contracts/openapi.json`, como faz o
   módulo sintético. Erros de negócio seguem `<MODULO>_<REGRA>` com 422 (ADR 0003).
7. **Registre na composição**: `ProjectReference` dos dois projetos em
   [App.Composition.csproj](../backend/src/App.Composition/App.Composition.csproj) e a instância
   em `ComposicaoModulos.Modulos`
   ([ComposicaoModulos.cs](../backend/src/App.Composition/ComposicaoModulos.cs)). Ao subir a API ou
   o host operacional, a validação da composição recusa declaração inválida com um dos códigos de
   [Composição no backend](#composição-no-backend).
8. **Dados do módulo.** A base ainda não oferece persistência por módulo: declarar
   `DadosGerenciados` não vazio encerra a inicialização com `MODULO_DADOS_NAO_SUPORTADOS`
   ([ADR 0005 §3](adr/0005-composicao-de-modulos.md#3-módulos-sem-dados-na-l3)). O primeiro
   módulo com dados decide, em ADR própria, esquema, migrations e retenção por módulo, seguindo as
   regras de [persistência e migrations](../.github/instructions/data-migrations-review.instructions.md)
   (migrations aplicadas só pelo perfil `migrations`, GRANTs mínimos ao runtime).
9. **Testes.** Os testes de arquitetura já cobrem qualquer projeto em `Modules/`, sem mudança.
   Acrescente testes unitários das regras e, para cada rota, teste de sucesso afirmando o conteúdo
   e de cada status de erro declarado, validando o `code`, reutilizando os `Fixtures` e `Support`
   de `Platform.IntegrationTests`. O módulo sintético é exercitado em
   [TestesVariantesSc004](../backend/tests/Platform.IntegrationTests/Modules/TestesVariantesSc004.cs).
10. **Telas no frontend.** O primeiro módulo com telas implementa o mecanismo da
    [Composição no frontend](#composição-no-frontend): `src/modules/<id>/`, o alias `@modules/<id>`,
    `src/app/composicao.ts` e as verificações de importação e de ids. As telas usam o kit
    `src/components/ui`, o `ClienteApi` e consultas com chave começando pelo id do módulo; o
    frontend segue a mesma fronteira e as mesmas dependências do backend.

O que a base **ainda não oferece** e o primeiro módulo real inaugura:

- persistência própria de módulo (esquema, migrations e retenção), com ADR;
- módulos no frontend (`src/modules`, lista `composicao.ts`, alias e verificações), conforme a
  ADR 0007 §4;
- teste que confere os ids da lista do frontend com os de `App.Composition`.
