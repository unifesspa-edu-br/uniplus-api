#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    printf 'Uso: %s <commit-da-main> <migration-de-origem>\n' "$0" >&2
    exit 1
fi

origem=$(git rev-parse --show-toplevel)
commit=$(git -C "$origem" rev-parse --verify "$1^{commit}")
migration=$2
if [[ ! $migration =~ ^[0-9]{14}_[A-Za-z0-9_]+$ ]]; then
    printf 'Nome de migration inválido: %s\n' "$migration" >&2
    exit 1
fi
if ! git -C "$origem" merge-base --is-ancestor "$commit" origin/main; then
    printf 'O commit informado não pertence ao histórico local de origin/main.\n' >&2
    exit 1
fi

diretorio_migrations=src/host/Unifesspa.UniPlus.Monolito.Persistencia/Migrations
ultima_migration=$(git -C "$origem" ls-tree --name-only "$commit" "$diretorio_migrations/" |
    sed -n 's|.*/\([0-9]\{14\}_[A-Za-z0-9_]*\)\.cs$|\1|p' | sort | tail -n 1)
if [[ $migration != "$ultima_migration" ]]; then
    printf 'A migration informada não é a última no commit. Última: %s\n' "$ultima_migration" >&2
    exit 1
fi

: "${UNIPLUS_JSON_DOS_PROCESSOS:?Defina UNIPLUS_JSON_DOS_PROCESSOS com o caminho absoluto da pasta dos documentos.}"
if [[ $UNIPLUS_JSON_DOS_PROCESSOS != /* || ! -d $UNIPLUS_JSON_DOS_PROCESSOS ]]; then
    printf 'UNIPLUS_JSON_DOS_PROCESSOS deve apontar para uma pasta existente com caminho absoluto.\n' >&2
    exit 1
fi

pasta_gerador=tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Migrations/RetratoDeAtualizacao
projeto=tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Unifesspa.UniPlus.Selecao.IntegrationTests.csproj
temporaria="$HOME/tmp/retrato-de-atualizacao/$commit"
destino="$origem/tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Migrations/Dados/retrato-main-$migration.sql"
if [[ -e $temporaria ]]; then
    printf 'A pasta temporária já existe: %s\n' "$temporaria" >&2
    exit 1
fi
if [[ ! -f $origem/$pasta_gerador/GeradorDoRetratoDeAtualizacao.cs ]]; then
    printf 'A classe geradora do retrato ainda não está disponível.\n' >&2
    exit 1
fi

mkdir -p "$(dirname "$temporaria")" "$(dirname "$destino")"
git -C "$origem" worktree add --detach "$temporaria" "$commit"
limpar() {
    git -C "$origem" worktree remove --force "$temporaria"
}
trap limpar EXIT
mkdir -p "$temporaria/$pasta_gerador"
cp -a "$origem/$pasta_gerador/." "$temporaria/$pasta_gerador/"
saida_temporaria="$temporaria/retrato.sql"
(
    cd "$temporaria"
    UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO="$saida_temporaria" \
    UNIPLUS_COMMIT_DA_MAIN="$commit" \
    UNIPLUS_MIGRATION_DE_ORIGEM="$migration" \
    UNIPLUS_JSON_DOS_PROCESSOS="$UNIPLUS_JSON_DOS_PROCESSOS" \
        dotnet test "$projeto" --filter 'FullyQualifiedName~GeradorDoRetratoDeAtualizacao'
)
if [[ ! -s $saida_temporaria ]]; then
    printf 'O gerador não produziu o retrato.\n' >&2
    exit 1
fi
cp "$saida_temporaria" "$destino"
printf 'Retrato gravado em %s\n' "$destino"
