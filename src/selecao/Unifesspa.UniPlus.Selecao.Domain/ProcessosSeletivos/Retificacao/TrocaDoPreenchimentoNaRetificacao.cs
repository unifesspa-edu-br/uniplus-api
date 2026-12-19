namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>O que a versão publicada declara sobre o preenchimento das vagas.</summary>
public sealed record SituacaoDoPreenchimentoPublicado(bool TemOrdemAntiga, bool TemPreenchimento, bool ClassificacaoPublicada);

/// <summary>Confere a troca da ordem antiga pela declaração do preenchimento.</summary>
internal static class TrocaDoPreenchimentoNaRetificacao
{
    private const string Ordem = "/ordemDeRemanejamento";

    internal static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes, SituacaoDoPreenchimentoPublicado? situacao) =>
        situacao is not null && (AlteracoesDoDocumento.DoPreenchimento(alteracao) && !situacao.TemPreenchimento
            || DaOrdem(alteracao) && situacao.TemOrdemAntiga && !situacao.TemPreenchimento && IncluiPreenchimento(alteracoes));

    internal static string? Orientacao(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao) =>
        DaOrdem(alteracao) ? "A ordem de remanejamento só sai junto com a declaração do preenchimento das vagas."
        : AlteracoesDoDocumento.DoPreenchimento(alteracao) && situacao?.TemPreenchimento == true
            ? "O preenchimento das vagas já publicado só poderá mudar enquanto o resultado da classificação não estiver publicado, e essa mudança ainda não está liberada." : null;

    private static bool DaOrdem(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == Ordem && alteracao.Ponteiro == Ordem;

    private static bool IncluiPreenchimento(AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(static item => item.Bloco == AlteracoesDoDocumento.BlocoDoPreenchimento && item.Ponteiro == AlteracoesDoDocumento.BlocoDoPreenchimento);
}
