namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Confere as diferenças aceitas na retificação.</summary>
public static class AlteracoesAceitasNaRetificacao
{
    private const string BlocoDasFases = "/cronograma/fases";
    private const string BlocoDasEtapas = "/etapas";
    private const string Inicio = "inicio";
    private const string Fim = "fim";

    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, ManifestacaoDeInteresse? manifestacaoPublicada = null)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);

        return
        [
            .. alteracoes.Itens
                .Where(alteracao => !Aceita(alteracao, manifestacaoPublicada) && !DentroDeParteIncluida(alteracao, alteracoes))
                .DistinctBy(static alteracao => alteracao.Ponteiro, StringComparer.Ordinal)
                .Select(static alteracao => new FieldError(alteracao.Ponteiro, Recusa(alteracao))),
        ];
    }

    private static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, ManifestacaoDeInteresse? manifestacaoPublicada) =>
        PrazoDaParte(alteracao)
        || ChaveDePreAnaliseDaFase(alteracao)
        || alteracao.Bloco == "/motivosDeDecisao"
        || (manifestacaoPublicada is null && alteracao.Ponteiro == "/manifestacaoDeInteresse")
        || ParteIncluida(alteracao)
        || BancaIncluida(alteracao)
        || ParteDaExigencia(alteracao)
        || alteracao.Ponteiro.StartsWith(AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao + "/", StringComparison.Ordinal)
        || alteracao.Ponteiro == AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao;

    private static bool PrazoDaParte(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Chave is not null && alteracao.Bloco is BlocoDasFases or BlocoDasEtapas
        && alteracao.Campo is Inicio or Fim;

    private static bool ChaveDePreAnaliseDaFase(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == BlocoDasFases && alteracao.Chave is not null && alteracao.Campo == "etapaDePreAnaliseChave";

    internal static bool ParteIncluida(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco is BlocoDasFases or BlocoDasEtapas && alteracao.Chave is not null
        && alteracao.Campo is null && alteracao.Tipo == TipoDaAlteracao.ParteIncluida;

    /// <summary>Indica a inclusão de banca em fase ou etapa existente.</summary>
    public static bool BancaIncluida(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        return alteracao.Chave is not null && alteracao.Tipo == TipoDaAlteracao.ParteIncluida
            && ((alteracao.Bloco == BlocoDasFases && alteracao.Campo == "bancasRequeridas")
                || (alteracao.Bloco == BlocoDasEtapas && alteracao.Campo == "bancas"));
    }

    private static bool DentroDeParteIncluida(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(incluida => ParteIncluida(incluida)
            && alteracao.Ponteiro.StartsWith(incluida.Ponteiro + "/", StringComparison.Ordinal));

    private static bool ParteDaExigencia(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.PonteiroDasExigencias && alteracao.Chave is not null
        && alteracao.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada;

    private static DomainError Recusa(AlteracoesDoDocumento.Alteracao alteracao) => new(
        RetificacaoErrorCodes.AlteracaoAindaNaoAceita,
        alteracao.Campo is null
            ? "A retificação aceita mudanças no início e no fim de fases e etapas, pré-análise de fase não iniciada, inclusão e retirada de exigências de documento, inclusão de novas fases e etapas ao fim com seus motivos, inclusão de bancas novas e declaração de manifestação de interesse quando não prevista."
            : "A retificação ainda não aceita mudar este valor. São aceitas mudanças no início e no fim de fases e etapas, pré-análise de fase não iniciada, inclusão e retirada de exigências de documento, inclusão de novas fases e etapas ao fim com seus motivos, inclusão de bancas novas e declaração de manifestação de interesse quando não prevista.");
}
