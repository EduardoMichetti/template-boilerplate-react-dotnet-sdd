# Contrato: checklist de pré-publicação e roteiro da cópia sem histórico

**Spec**: [spec.md](../spec.md) (FR-016–FR-019, FR-024) | **Research**: R4, R5, R6, R12

Este contrato vira `docs/preparacao-copia-aberta.md`. Os comandos são de referência e o documento
final os fixa. A execução no GitHub (criar o repositório, marcar como modelo, tornar o original
privado) é do mantenedor. No aceite desta especificação, os passos 2 a 5 são ensaiados pelo
agente numa pasta temporária; o mantenedor refaz a geração final ao publicar.

## Roteiro

1. **Pré-condição**: documentação desta especificação mesclada na `main` do repositório atual,
   árvore limpa, CIs verdes.
2. **Gerar a cópia** num diretório fora do repositório atual, só com arquivos versionados:
   `git archive --format=tar -o <pasta-temporária>/copia.tar HEAD`, depois
   `tar -xf <pasta-temporária>/copia.tar -C <dir-copia>` e remoção do `.tar` (sem `.git`, sem
   ignorados). Sem pipe entre `git` e `tar`: o Windows PowerShell 5.1 e o PowerShell 7 antes da
   7.4 corrompem dados binários em pipe.
3. **Ajustes só da cópia**: remover de `.gitleaksignore` os fingerprints de commits antigos e o
   comentário de triagem deles (R5). `LICENSE` fica como está (mantenedor como autor, P13).
4. **Commit único**: `git init -b main`, `git add -A`, `git commit` com mensagem de importação
   inicial e autoria do mantenedor.
5. **Aplicar a checklist** (P01–P14) na cópia e registrar o resultado (sem valores reais).
6. **Manual do mantenedor**: criar o repositório público vazio; enviar a `main` da cópia; marcar
   como repositório modelo (Settings → Template repository); ativar Private vulnerability
   reporting; conferir os CIs do primeiro push; tornar o repositório atual privado.
7. **Opcional pós-publicação** (FR-024): a condição da decisão D3 (repositório privado sem GitHub
   Advanced Security) deixa de valer no repositório público; ativar CodeQL e Dependency Review
   exige decisão registrada e PR próprio.

## Itens

| Id | Verifica | Como | Esperado |
|---|---|---|---|
| P01 | Segredos | Gitleaks em modo git sobre a cópia, imagem fixada por digest em `frontend-ci.yml` | 0 achados (ou triagem por fingerprint exato, R5) |
| P02 | Valores reais de homologação | `git grep -F -i -n` com os valores da lista do cofre passados como `-e`, a partir de uma variável da sessão, sem arquivo (R4); depois, apagar a variável e a área de transferência | Nenhuma ocorrência |
| P03 | IPs | `git grep -n -E` por IPv4 fora de `127.0.0.0/8`, `0.0.0.0`, `10/8`, `172.16/12`, `192.168/16`, faixas de documentação e versões de pacote | Nenhum IP real |
| P04 | Domínios e e-mails | `git grep` por e-mails e domínios fora de `example.invalid`, `exemplo.invalido`, `example.com`, `localhost` e domínios de terceiros públicos (GitHub, nuget, npm, docs) | Só placeholders e terceiros públicos |
| P05 | Dados pessoais | Revisão dos achados de P04 e busca pelo nome do mantenedor | Nome só em `LICENSE`/autoria, conforme P13 |
| P06 | Arquivos indevidos | Listar arquivos da cópia e comparar com `git ls-files` do original; procurar `.env*.local`, `keyrings/`, `TestResults/`, `*.pfx`, `node_modules/`, `dist/` | Iguais; nenhum indevido |
| P07 | Links internos | Verificador de links (R6) sobre a cópia | 0 quebrados |
| P08 | Links para o histórico | `git grep -n -E "github.com/.*/(pull|commit|tree)/"` e menção ao repositório privado | Nenhum link clicável para o histórico privado |
| P09 | Nota de histórico | Conferir a nota no topo dos registros listados no data-model §1 | Presente em todos |
| P10 | README | Primeira tela com o que é e a imagem; links da trilha | Conforme contrato de estrutura |
| P11 | Workflows | Diff de `.github/workflows/` entre a `main` e a cópia | Sem diferença (FR-024) |
| P12 | Commit único | `git log --oneline` na cópia | 1 commit (2, se a triagem do R5 exigir, registrado) |
| P13 | Licença e autoria | Ler `LICENSE` | MIT com o mantenedor como autor do copyright |
| P14 | Política de segurança | `SECURITY.md` presente e linkado no README | Presente |
