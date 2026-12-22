# Publicação: visão geral

Ponto de partida para publicar uma instalação por empresa: o que contratar, em que ordem ler os guias, quando considerar a empresa "no ar" e o que vale para qualquer hospedagem. Os comandos ficam nos guias desta pasta; aqui só há o mapa.

- [O que contratar](#o-que-contratar)
- [Ordem de leitura](#ordem-de-leitura)
- [Quando a empresa está no ar](#quando-a-empresa-está-no-ar)
- [Específico da homologação e válido para qualquer hospedagem](#específico-da-homologação-e-válido-para-qualquer-hospedagem)
- [Resumo do desenho de publicação](#resumo-do-desenho-de-publicação)

## O que contratar

| Item | Para que serve |
| :--- | :--- |
| Servidor (VPS) | Roda o painel de implantação e uma instalação por empresa. Capacidade em [capacidade-vps.md](../notas/capacidade-vps.md). |
| Domínio | Um nome por empresa, com HTTPS. |
| Armazenamento externo de cópias | Guarda as cópias do banco fora do servidor. |
| Registro de imagens | Guarda as imagens validadas pelo CI, lidas pelo servidor. |
| Canal de aviso | Recebe o aviso quando uma cópia ou a limpeza de sessões falha. |

Custo mensal de referência, em faixas e datado: [decisões de stack](../decisoes-stack.md#custo-mensal-de-referência).

## Ordem de leitura

1. [Preparação do ambiente](preparacao-ambiente.md): servidor, painel com 2FA, DNS, armazenamento de cópias, canal de aviso e leitura do registro de imagens.
2. [Publicação e atualização](publicacao.md): publicar uma empresa, agendar a limpeza semanal de sessões e atualizar a versão publicada.
3. [Cópias, restauração e recuperação](recuperacao.md): cópias por empresa, restauração validada, liberação e reconstrução após perda do servidor.
4. [Registro dos ensaios](ensaios-restauracao.md): ensaios realizados (data, empresa, ponto, tempos, resultado).

Onde está cada assunto: decisões em [ADR 0008](../adr/0008-publicacao-e-recuperacao-no-dokploy.md) (research D40–D51); contrato dos comandos e scripts em [operations §10](../../specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador); roteiro de validação em [quickstart §13–§18](../../specs/001-fullstack-foundation/quickstart.md#l4--publicação-e-recuperação-roteiro-de-validação). Os guias são escritos para quem opera, passo a passo, com o que esperar em cada comando:

| Tópico | Guia |
| :--- | :--- |
| VPS, Dokploy com 2FA, DNS, buckets e tokens do R2 (com a sonda [sonda-r2.sh](../../infra/scripts/sonda-r2.sh)), bot do Telegram, leitura do GHCR | [preparacao-ambiente.md](preparacao-ambiente.md) |
| Publicar uma empresa: registro dos valores ([gerar-valores-empresa.ps1](../../infra/scripts/gerar-valores-empresa.ps1)), Compose Raw, variáveis, certificado, primeira migration, conta sintética, domínio e rede do proxy, verificações | [publicacao.md §1–§10](publicacao.md) |
| Limpeza semanal de sessões (Schedule Job no serviço `agendador`, aviso de falha) | [publicacao.md §9](publicacao.md#limpeza-semanal-de-sessões-a-partir-da-v2) |
| Atualizar a versão publicada (pausa curta, cópia `pre-atualizacao`, passo privilegiado, migration incremental, conferência por `diff`) e os dois caminhos de recuperação (migration falhou; versão nova falhou depois da migration) | [publicacao.md — Atualizar uma empresa](publicacao.md#atualizar-uma-empresa) |
| Cópias por empresa no R2, avisos, restauração no banco de preparo com promoção validada, liberação (`revogar-todas`, `revisar`), ensaio e reconstrução após perda da VPS | [recuperacao.md](recuperacao.md) |
| Ensaios realizados (data, empresa, ponto, tempos, resultado) | [ensaios-restauracao.md](ensaios-restauracao.md) |

## Quando a empresa está no ar

Considere a empresa no ar quando as três condições valem:

1. **HTTPS respondendo** no domínio da empresa.
2. **Primeira cópia externa feita** e visível no armazenamento de cópias.
3. **Restauração ensaiada**: uma cópia foi restaurada no banco de preparo e promovida com a validação descrita em [recuperação](recuperacao.md).

## Específico da homologação e válido para qualquer hospedagem

| Específico da hospedagem da homologação | Vale para qualquer hospedagem |
| :--- | :--- |
| Dokploy como painel e o Traefik dele como proxy | Um Compose por empresa, com o desenho do [resumo abaixo](#resumo-do-desenho-de-publicação) |
| Armazenamento de cópias no R2 | Rede isolada por empresa; a `api` não publica porta |
| Registro de imagens no GHCR privado | Imagens por tag imutável, validadas pelo CI, sem `latest` |
| Aviso de falhas no Telegram | Cópias externas por empresa e restauração nunca no banco em uso |
| Schedule Job do Dokploy para a limpeza de sessões | Agendamento externo da limpeza, com aviso de falha |

## Resumo do desenho de publicação

- **Um Compose Raw por empresa** ([infra/dokploy/compose.publicacao.yaml](../../infra/dokploy/compose.publicacao.yaml)): `postgres`, `api`, `agendador` e os profiles pontuais `migrations` e `operations`; só `image:` (nunca `build:`), nenhuma porta publicada e nenhum bind mount (o CI confere). Variáveis por empresa na aba Environment ([.env.publicacao.example](../../infra/dokploy/.env.publicacao.example)); cada serviço recebe só a própria credencial.
- **Rede isolada por empresa:** a `api` fica só na rede da empresa, à qual o Traefik do Dokploy se liga; HTTPS com Let's Encrypt e redirecionamento `308` pelo Traefik.
- **Imagens validadas:** [publicacao-imagens.yml](../../.github/workflows/publicacao-imagens.yml) roda Backend CI e Frontend CI num commit da `main` e só então publica `bps-api`, `bps-migrations`, `bps-operations` e `bps-postgres` no GHCR privado com a mesma tag `sha-<12 hex>`; sem `latest`, tag existente nunca sobrescrita. A `api` registra a versão no log `Aplicação iniciada. VersaoImagem: …`.
- **Scripts privilegiados na imagem `bps-postgres`** ([infra/docker/](../../infra/docker/)): preparo e promoção da restauração, reaplicação de privilégios, impressão do banco para comparação e preparo do agendador.
- **Cópias:** rotinas `diaria` (7), `semanal` (4) e `pre-atualizacao` (3) por empresa, cada uma no próprio bucket do R2 com token restrito, regras de expiração como segunda barreira e aviso de falha no Telegram. RPO 24 h e RTO 4 h na homologação ([recuperacao.md §1](recuperacao.md#1-valores-de-recuperabilidade-ambiente-de-validação-l4)).
- **Restauração nunca no banco em uso:** sempre em `<banco>_restauracao`, promovida só depois de conferir o marcador da empresa e reaplicar os privilégios; o banco anterior fica preservado como `<banco>_anterior_<UTC>`.
- **Verificação local da restauração:** [verificar-restauracao.sh](../../infra/scripts/verificar-restauracao.sh) exercita preparo, alvo errado, promoção, privilégios e o agendador com as quatro imagens (também no CI).

Decisões em [ADR 0008](../adr/0008-publicacao-e-recuperacao-no-dokploy.md); capacidade do servidor em [capacidade-vps.md](../notas/capacidade-vps.md).
