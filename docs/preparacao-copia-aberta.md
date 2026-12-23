# Preparação da cópia aberta

Roteiro e checklist para publicar este repositório como cópia pública **sem o histórico privado**:
gerar a cópia, verificar que nada identifica o ambiente do mantenedor e entregar o resultado como
repositório modelo.

- [Antes de começar](#antes-de-começar)
- [Roteiro](#roteiro)
- [Atualizar o modelo público](#atualizar-o-modelo-público)
- [Checklist P01–P14](#checklist-p01p14)
- [Anexo: verificador de links](#anexo-verificador-de-links)

## Antes de começar

- Os passos 1 a 5 são verificáveis a partir do repositório; o passo 6 (GitHub) e o passo 7 são do
  mantenedor.
- Os comandos são de PowerShell (Windows PowerShell 5.1 ou PowerShell 7). Cada um usa só o que
  existe no repositório ou no sistema; caminhos entre `<>` são marcadores a trocar.
- Marcadores usados: `<repo-original>` (este repositório, na `main`), `<dir-copia>` (pasta nova e
  vazia, **fora** do repositório) e `<pasta-temporária>` (pasta de trabalho descartável, também
  fora).
- Nada neste documento, nem o resultado da checklist, registra valor real de ambiente (IP, domínio,
  nome de empresa de teste, credencial). O resultado de cada item é "passou", "não passou" ou
  "houve / não houve ocorrência".

## Roteiro

1. **Pré-condição.** A documentação está mesclada na `main`, a árvore está limpa
   (`git status --short` vazio) e os CIs da `main` estão verdes.
2. **Gerar a cópia** só com os arquivos versionados, sem `.git` e sem arquivos ignorados:

   ```powershell
   git -C <repo-original> archive --format=tar -o <pasta-temporária>/copia.tar HEAD
   New-Item -ItemType Directory -Path <dir-copia> | Out-Null
   tar -xf <pasta-temporária>/copia.tar -C <dir-copia>
   Remove-Item <pasta-temporária>/copia.tar
   ```

   Não há pipe entre `git` e `tar` de propósito: o Windows PowerShell 5.1 e o PowerShell anterior
   à 7.4 corrompem dados binários passados por pipe.
3. **Ajustes só da cópia.** Em `<dir-copia>/.gitleaksignore`, remover os fingerprints de commits
   antigos e o comentário de triagem que os acompanha: esses commits não existem na cópia.
   O `LICENSE` não muda.
4. **Commit único.** Na cópia, com a identidade do mantenedor configurada (`user.name` e
   `user.email`):

   ```powershell
   git -C <dir-copia> init -b main
   git -C <dir-copia> add -A
   # O tar do Windows não preserva o bit de executável: reaplicar a partir do original.
   $executaveis = git -C <repo-original> ls-files -s | Where-Object { $_ -match '^100755 ' } |
     ForEach-Object { ($_ -split "`t", 2)[1] }
   if ($executaveis) { git -C <dir-copia> update-index --chmod=+x -- @executaveis }
   git -C <dir-copia> commit -m "chore: importação inicial"
   ```

   Sem o bit de executável, os scripts de `infra/` falham no CI com `Permission denied`.
5. **Aplicar a checklist** (P01–P14, abaixo) na cópia e anotar o resultado de cada item.
6. **Manual do mantenedor, no GitHub:**
   1. criar o repositório público vazio, sem README, `.gitignore` nem licença;
   2. criar a variável de repositório `DESATIVAR_PUBLICACAO_IMAGENS` = `true` (Settings → Secrets
      and variables → Actions → Variables) **antes** do primeiro push: o modelo público só valida o
      código e não publica imagens; ele **não** recebe acesso de escrita aos pacotes do dono;
   3. enviar a `main` da cópia;
   4. marcar como repositório modelo (Settings → Template repository);
   5. em Settings → Advanced Security: ativar o **Private vulnerability reporting** (sem isso, o
      canal descrito em [SECURITY.md](../SECURITY.md) não funciona), Dependency graph, Automatic
      dependency submission, Dependabot alerts, Secret Protection e Push protection; deixar
      **desligadas** as Dependabot security updates (o público espelha o original: a correção entra
      no original e chega pela próxima atualização) e o CodeQL (passo 7);
   6. proteger a `main` com um ruleset ativo, sem bypass (Settings → Rules → Rulesets): bloquear
      exclusão e force push e exigir pull request, com zero aprovações. **Não** exigir status
      checks: os CIs têm filtro de caminhos, e um pull request só de documentação ficaria travado
      esperando um check que nunca roda;
   7. restringir o Actions (Settings → Actions → General): permitir só ações do dono, as criadas
      pelo GitHub e `gitleaks/gitleaks-action@*`; exigir ações fixadas por SHA; exigir aprovação
      para workflows de pull requests de todos os contribuidores externos; permissões padrão do
      workflow só de leitura; não deixar o Actions criar nem aprovar pull requests;
   8. fechar a interação de terceiros (Settings → General): sem colaboradores; Issues, Wiki,
      Discussions e Projects desligados; pull requests criados só por colaboradores; comentários em
      commits desligados; apagar automaticamente a branch depois do merge;
   9. conferir os CIs do primeiro push (o job `Imagens (GHCR)` aparece como ignorado);
   10. tornar o repositório atual privado e deixar o acesso de Actions dos pacotes só para ele.
7. **Opcional, depois de publicado.** A decisão de manter CodeQL e Dependency Review fora vale
   enquanto o repositório for privado sem GitHub Advanced Security. No repositório público essa
   condição deixa de valer; ativá-los exige decisão registrada e pull request próprio.

## Atualizar o modelo público

O desenvolvimento continua no repositório original. Cada atualização entra no modelo público como
**um commit novo, por pull request**, com os CIs como gate: a `main` do público bloqueia force push
e exclusão (passo 6.6), então o histórico já publicado nunca é reescrito.

1. **Pré-condição.** A mesma do passo 1 do roteiro, no repositório original.
2. **Clonar o público e abrir a branch** numa pasta nova (`<dir-atualizacao>`), fora do original:

   ```powershell
   git clone https://github.com/<dono>/<repo-publico>.git <dir-atualizacao>
   git -C <dir-atualizacao> switch -c atualizacao/<aaaa-mm-dd>
   ```

3. **Substituir o conteúdo** pelo da `main` do original, mantendo o `.gitleaksignore` do público
   (os fingerprints do original apontam para commits que não existem lá):

   ```powershell
   git -C <dir-atualizacao> rm -r -q .
   git -C <repo-original> archive --format=tar -o <pasta-temporária>/copia.tar HEAD
   tar -xf <pasta-temporária>/copia.tar -C <dir-atualizacao>
   Remove-Item <pasta-temporária>/copia.tar
   git -C <dir-atualizacao> checkout HEAD -- .gitleaksignore
   git -C <dir-atualizacao> add -A
   ```

4. **Bit de executável e commit**, como no passo 4 do roteiro (trocando `<dir-copia>` por
   `<dir-atualizacao>`), com a mensagem `chore: atualização a partir de <commit curto do original>`.
5. **Checklist P01–P14** em `<dir-atualizacao>`. No P12, o esperado passa a ser um commit à frente da
   `main` do público (`git -C <dir-atualizacao> log --oneline origin/main..HEAD`).
6. **Pull request no público.** Enviar a branch (`git -C <dir-atualizacao> push -u origin HEAD`),
   abrir o pull request, esperar `Backend CI` e `Frontend CI` verdes e mesclar. Se a atualização
   só mexer em documentação, os CIs não rodam (filtro de caminhos) e nada fica pendente.

## Checklist P01–P14

Todos os comandos rodam na cópia (`<dir-copia>`), salvo onde dito. **Esperado** é o critério de
aprovação.

| Id | Verifica | Esperado |
| :--- | :--- | :--- |
| [P01](#p01--segredos) | Segredos | 0 achados (ou triagem por fingerprint exato) |
| [P02](#p02--valores-reais-de-homologação) | Valores reais de homologação | Nenhuma ocorrência |
| [P03](#p03--endereços-ip) | Endereços IP | Nenhum IP real |
| [P04](#p04--domínios-e-e-mails) | Domínios e e-mails | Só placeholders e terceiros públicos |
| [P05](#p05--dados-pessoais) | Dados pessoais | Nome do mantenedor só em `LICENSE` |
| [P06](#p06--arquivos-indevidos) | Arquivos indevidos | Lista igual à do original; nenhum indevido |
| [P07](#p07--links-internos) | Links internos | 0 quebrados |
| [P08](#p08--links-para-o-histórico) | Links para o histórico | Nenhum link clicável para o histórico privado |
| [P09](#p09--nota-de-histórico) | Nota de histórico | Presente nos sete registros |
| [P10](#p10--readme) | README | Primeira tela com o que é e a imagem |
| [P11](#p11--workflows) | Workflows | Sem diferença |
| [P12](#p12--commit-único) | Commit único | 1 commit (2 se a triagem do P01 exigir) |
| [P13](#p13--licença-e-autoria) | Licença e autoria | MIT, mantenedor como autor |
| [P14](#p14--política-de-segurança) | Política de segurança | Presente e linkada no README |

### P01 — Segredos

Gitleaks em modo `git` sobre a cópia, com a mesma imagem fixada por digest que o CI do frontend
usa (a variável `IMAGEM_GITLEAKS` de `.github/workflows/frontend-ci.yml`):

```powershell
$imagem = (Select-String -Path <dir-copia>/.github/workflows/frontend-ci.yml -Pattern '^\s*IMAGEM_GITLEAKS:\s*(\S+)').Matches[0].Groups[1].Value
docker run --rm -v "<dir-copia>:/alvo:ro" $imagem git /alvo --no-banner --redact
```

**Esperado:** 0 achados. Se houver falso positivo, triar por **fingerprint exato**
(`commit:arquivo:regra:linha`) em `.gitleaksignore`, num segundo commit da cópia (o commit único
muda os hashes): nunca por regra nem por caminho inteiro. Registrar a triagem.

### P02 — Valores reais de homologação

Busca pelos valores reais do ambiente do mantenedor (domínios, IPs, nomes de aplicação, bancos,
logins, buckets, canais de aviso). A lista fica no cofre de senhas, **nunca em arquivo, no
repositório ou na conversa com o agente**. Como copiar o comando também usa a área de
transferência, o bloco para e espera: cole e rode o bloco; quando aparecer a pergunta, copie a lista
do cofre (um valor por linha) e só então tecle Enter.

```powershell
function Find-ValoresReais([string] $Pasta) {
  Read-Host 'Agora copie a lista do cofre (um valor por linha) e tecle Enter' | Out-Null
  $valores = @(Get-Clipboard | Where-Object { $_ })
  Set-Clipboard -Value $null
  if ($valores.Count -eq 0) { return 'ERRO: área de transferência vazia' }
  if ($valores -match 'Find-ValoresReais') { return 'ERRO: a área de transferência tinha o comando, não a lista' }
  $argumentos = $valores | ForEach-Object { '-e'; $_ }
  git -C $Pasta grep -F -i -n @argumentos
  switch ($LASTEXITCODE) {
    0 { 'HOUVE ocorrência' }
    1 { 'NÃO houve ocorrência' }
    default { "ERRO: git grep saiu com código $LASTEXITCODE; a busca não valeu" }
  }
}
Find-ValoresReais '<dir-copia>'
```

A função lê a lista, limpa a área de transferência e descarta as variáveis ao terminar.
`git grep` sai com código 0 quando acha, 1 quando não acha e outro código em erro; erro não conta
como "não houve". **Esperado:** "NÃO houve ocorrência". Se houver, a saída lista arquivo e linha:
substitua o valor por um placeholder no repositório original, gere a cópia de novo (passos 2 a 4)
e repita. Quem executa o roteiro com apoio de um agente
informa a ele só "houve" ou "não houve", nunca a lista nem as linhas.

### P03 — Endereços IP

```powershell
git -C <dir-copia> grep -n -I -E '\b([0-9]{1,3}\.){3}[0-9]{1,3}\b' |
  Where-Object { $_ -notmatch '\b(127\.\d+\.\d+\.\d+|0\.0\.0\.0|10\.\d+\.\d+\.\d+|172\.(1[6-9]|2\d|3[01])\.\d+\.\d+|192\.168\.\d+\.\d+|192\.0\.2\.\d+|198\.51\.100\.\d+|203\.0\.113\.\d+)\b' }
```

O que sobra deve ser só número de versão de pacote ou de contrato (`x.y.z.w`), nunca endereço.
**Esperado:** nenhum IP real. Cada sobra é lida e justificada no registro.

### P04 — Domínios e e-mails

```powershell
# e-mails
git -C <dir-copia> grep -n -I -o -E '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}' |
  Where-Object { $_ -notmatch '@(example\.(com|invalid)|exemplo\.invalido|localhost|users\.noreply\.github\.com)\b' }
# domínios
git -C <dir-copia> grep -n -I -o -E '\b([a-z0-9-]+\.)+(com|net|org|io|dev|app|br|cloud|xyz|online|site)\b' |
  Where-Object { $_ -notmatch '(example\.(com|invalid)|exemplo\.invalido|localhost|github\.com|githubusercontent\.com|ghcr\.io|nuget\.org|npmjs\.(com|org)|microsoft\.com|docker\.(com|io)|shields\.io|mozilla\.org|w3\.org|postgresql\.org|nodejs\.org|react\.dev|learn\.microsoft\.com)' }
```

**Esperado:** só placeholders (`example.invalid`, `exemplo.invalido`, `example.com`, `localhost`) e
domínios públicos de terceiros (GitHub, NuGet, npm, documentação). Cada sobra é lida; o que não
for placeholder nem terceiro público vira placeholder no original.

### P05 — Dados pessoais

Revisar à mão as sobras do P04 e buscar o nome do mantenedor (troque pelo nome e pelo sobrenome
usados no `LICENSE`):

```powershell
git -C <dir-copia> grep -n -I -i -e '<nome-do-mantenedor>' -e '<sobrenome-do-mantenedor>'
```

**Esperado:** o nome aparece só em `LICENSE` (autoria, conforme P13) e, se for o caso, no aviso de
copyright de documentos de autoria; nada em exemplos, logs, registros de ensaio ou nomes de
contas de teste.

### P06 — Arquivos indevidos

Comparar a lista de arquivos da cópia com a do original e procurar o que nunca deve ser
versionado:

```powershell
$original = git -C <repo-original> ls-files | Sort-Object
Push-Location <dir-copia>
$copia = Get-ChildItem -Recurse -File -Force |
  ForEach-Object { $_.FullName.Substring((Get-Location).Path.Length + 1).Replace('\', '/') } |
  Where-Object { $_ -notlike '.git/*' } | Sort-Object
Pop-Location
Compare-Object $original $copia
$copia | Where-Object { $_ -match '(^|/)(\.env[^/]*\.local|keyrings|TestResults|node_modules|dist)(/|$)|\.pfx$' }
# Permissões (modo do Git) de cada arquivo, já com o commit da cópia feito.
function Get-Modos([string] $Pasta) {
  git -C $Pasta ls-files -s | ForEach-Object { '{0} {1}' -f ($_ -split ' ', 2)[0], ($_ -split "`t", 2)[1] } | Sort-Object
}
Compare-Object (Get-Modos <repo-original>) (Get-Modos <dir-copia>)
```

**Esperado:** os dois `Compare-Object` sem saída (mesmos arquivos e mesmas permissões, inclusive o bit
de executável dos scripts) e nenhum arquivo na linha do meio.

### P07 — Links internos

Rodar o [verificador de links](#anexo-verificador-de-links) na raiz da cópia
(`git ls-files "*.md"`, já com o commit único feito). **Esperado:** 0 links quebrados.

### P08 — Links para o histórico

```powershell
git -C <dir-copia> grep -n -I -E 'github\.com/[^ )]*/(pull|commit|tree|compare)/'
git -C <dir-copia> grep -n -I -i -F '<nome-do-repositório-original>'
```

**Esperado:** nenhum link clicável para pull request, commit, branch ou para o repositório
privado. Citação em texto simples (por exemplo, "PR 12" num registro histórico) é aceita, porque
os registros trazem a nota do P09.

### P09 — Nota de histórico

```powershell
$registros = 'specs/001-fullstack-foundation/plan.md','specs/001-fullstack-foundation/tasks.md',
  'specs/001-fullstack-foundation/spec.md','specs/001-fullstack-foundation/research.md',
  'specs/002-administracao-contas-interface/plan.md','specs/002-administracao-contas-interface/tasks.md',
  'docs/operacao/ensaios-restauracao.md'
foreach ($r in $registros) {
  $topo = Get-Content "<dir-copia>/$r" -TotalCount 12
  '{0}: {1}' -f $r, [bool]($topo -match 'Registro do repositório de origem')
}
```

**Esperado:** `True` nos sete arquivos.

### P10 — README

Ler a prévia do `README.md`: o que é o projeto e a imagem do mapa aparecem antes do primeiro
título `##`, e os links da trilha "Comece aqui" abrem. Conferir também o tamanho:

```powershell
(Get-Content <dir-copia>/README.md).Count   # esperado: até 140
```

### P11 — Workflows

```powershell
git diff --no-index --stat <repo-original>/.github/workflows <dir-copia>/.github/workflows
```

**Esperado:** sem saída (nenhuma diferença). A publicação não muda pipeline.

### P12 — Commit único

```powershell
git -C <dir-copia> log --oneline
```

**Esperado:** 1 commit. São aceitos 2 se a triagem do P01 exigiu um segundo commit; nesse caso,
registrar.

### P13 — Licença e autoria

```powershell
Get-Content <dir-copia>/LICENSE -TotalCount 4
```

**Esperado:** licença MIT, com o mantenedor como titular do copyright, igual à do original.

### P14 — Política de segurança

```powershell
Test-Path <dir-copia>/SECURITY.md
Select-String -Path <dir-copia>/README.md -Pattern 'SECURITY\.md'
```

**Esperado:** `True` e uma linha do README que linka o arquivo.

## Anexo: verificador de links

Script Node sem dependências para o P07. Salve fora do repositório (por exemplo, em
`<pasta-temporária>/verificar-links.js`) e rode na raiz da cópia:
`node <pasta-temporária>/verificar-links.js`. Confere, em todo `.md` versionado, links e imagens
relativos, inclusive em tabelas, e as âncoras pela regra do GitHub (minúsculas, acentos mantidos,
espaços viram `-`, pontuação removida, sufixo `-1` em títulos repetidos). Ignora `http(s):` e
`mailto:` e o que está em blocos de código ou em código inline (o GitHub não transforma esse texto
em link).

```js
const fs = require('fs'), path = require('path'), { execSync } = require('child_process');
const semCodigo = (t) => t.replace(/^(```|~~~)[\s\S]*?^\1/gm, '');
const ancoras = new Map();
function dasAncoras(arq) {
  if (ancoras.has(arq)) return ancoras.get(arq);
  const usados = new Map(), res = new Set();
  for (const m of semCodigo(fs.readFileSync(arq, 'utf8')).matchAll(/^#{1,6}\s+(.+?)\s*#*\s*$/gm)) {
    const base = m[1].replace(/[`*]/g, '').toLowerCase()
      .replace(/[^\p{L}\p{N}\s_-]/gu, '').trim().replace(/\s/g, '-');
    const n = usados.get(base) || 0; usados.set(base, n + 1);
    res.add(n ? `${base}-${n}` : base);
  }
  ancoras.set(arq, res); return res;
}
const arquivos = execSync('git ls-files "*.md"', { encoding: 'utf8' }).split('\n').filter(Boolean);
let total = 0, quebrados = 0;
for (const arq of arquivos) {
  for (const m of semCodigo(fs.readFileSync(arq, 'utf8')).replace(/`[^`\n]*`/g, '').matchAll(/!?\[[^\]]*\]\(\s*<?([^)\s>]+)>?[^)]*\)/g)) {
    const link = m[1]; if (/^(https?:|mailto:)/i.test(link)) continue;
    total++;
    const [caminho, ancora] = link.split('#');
    const alvo = caminho ? path.resolve(path.dirname(arq), decodeURI(caminho)) : path.resolve(arq);
    let ok = fs.existsSync(alvo);
    if (ok && ancora && alvo.endsWith('.md')) ok = dasAncoras(alvo).has(decodeURIComponent(ancora).toLowerCase());
    if (!ok) { quebrados++; console.log(`QUEBRADO ${arq}: ${link}`); }
  }
}
console.log(`arquivos: ${arquivos.length}, links: ${total}, quebrados: ${quebrados}`);
process.exit(quebrados ? 1 : 0);
```
