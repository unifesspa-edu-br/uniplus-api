namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

/// <summary>O que a versão publicada declara sobre o preenchimento das vagas.</summary>
public sealed record SituacaoDoPreenchimentoPublicado(bool TemOrdemAntiga, bool TemPreenchimento, bool ResultadoDaClassificacaoPublicado);

/// <summary>Confere a mudança do preenchimento e a troca da ordem antiga.</summary>
internal static class MudancaDoPreenchimentoNaRetificacao
{
    private const string Ordem = "/ordemDeRemanejamento";

    internal static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes, SituacaoDoPreenchimentoPublicado? situacao) =>
        situacao is not null && (MudancaDoPreenchimentoAceita(alteracao, situacao) || TrocaDaOrdemAceita(alteracao, alteracoes, situacao));

    internal static DomainError? Recusa(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao) =>
        DaOrdem(alteracao) ? new(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, "A ordem de remanejamento só sai junto com a declaração do preenchimento das vagas.")
        : RecusaDaMudanca(alteracao, situacao);

    private static DomainError? RecusaDaMudanca(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao)
    {
        if (situacao is null || !AlteracoesDoDocumento.DoPreenchimento(alteracao) || MudancaDoPreenchimentoAceita(alteracao, situacao)) return null;
        if (OBlocoInteiro(alteracao) && !situacao.ResultadoDaClassificacaoPublicado) return RegrasDoPreenchimentoDasVagas.PreenchimentoNaoDeclarado();
        return new(RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda, "O preenchimento das vagas só muda enquanto nenhum resultado da classificação, preliminar ou definitivo, tiver sido publicado. Esse resultado já foi publicado: mantenha este campo como está na versão publicada.");
    }

    private static bool MudancaDoPreenchimentoAceita(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado situacao) =>
        AlteracoesDoDocumento.DoPreenchimento(alteracao) && !(situacao.TemPreenchimento && (situacao.ResultadoDaClassificacaoPublicado || OBlocoInteiro(alteracao)));

    private static bool OBlocoInteiro(AlteracoesDoDocumento.Alteracao alteracao) => alteracao.Ponteiro == AlteracoesDoDocumento.BlocoDoPreenchimento;

    private static bool TrocaDaOrdemAceita(AlteracoesDoDocumento.Alteracao alteracao, AlteracoesDoDocumento alteracoes, SituacaoDoPreenchimentoPublicado situacao) =>
        DaOrdem(alteracao) && situacao.TemOrdemAntiga && !situacao.TemPreenchimento && IncluiPreenchimento(alteracoes);

    private static bool DaOrdem(AlteracoesDoDocumento.Alteracao alteracao) => alteracao.Bloco == Ordem && alteracao.Ponteiro == Ordem;

    private static bool IncluiPreenchimento(AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(static item => item.Bloco == AlteracoesDoDocumento.BlocoDoPreenchimento && item.Ponteiro == AlteracoesDoDocumento.BlocoDoPreenchimento);
}
