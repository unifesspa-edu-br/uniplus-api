namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>O que a versão publicada declara sobre o preenchimento das vagas.</summary>
public sealed record SituacaoDoPreenchimentoPublicado(bool TemOrdemAntiga, bool TemPreenchimento, bool ClassificacaoPublicada);

/// <summary>Confere a troca da ordem antiga pela declaração do preenchimento.</summary>
internal static class TrocaDoPreenchimentoNaRetificacao
{
    private const string Preenchimento = "/preenchimentoDasVagas";
    private const string Ordem = "/ordemDeRemanejamento";

    internal static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes, SituacaoDoPreenchimentoPublicado? situacao) =>
        situacao is not null && (DoPreenchimento(alteracao) && !situacao.TemPreenchimento
            || DaOrdem(alteracao) && situacao.TemOrdemAntiga && !situacao.TemPreenchimento && IncluiPreenchimento(alteracoes));

    internal static string? Orientacao(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao) =>
        DaOrdem(alteracao) ? "A ordem de remanejamento só sai junto com a declaração do preenchimento das vagas."
        : DoPreenchimento(alteracao) && situacao?.TemPreenchimento == true
            ? "O preenchimento das vagas já publicado só muda depois do resultado da classificação, em etapa ainda não liberada." : null;

    private static bool DoPreenchimento(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == Preenchimento || alteracao.Bloco.StartsWith(Preenchimento + "/", StringComparison.Ordinal);

    private static bool DaOrdem(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == Ordem && alteracao.Ponteiro == Ordem;

    private static bool IncluiPreenchimento(AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(static item => item.Bloco == Preenchimento && item.Ponteiro == Preenchimento);
}
