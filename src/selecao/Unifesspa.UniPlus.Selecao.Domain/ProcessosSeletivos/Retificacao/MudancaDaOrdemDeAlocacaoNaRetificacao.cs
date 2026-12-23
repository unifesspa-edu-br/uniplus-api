namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A troca da versão da regra de ordem de alocação: é o único valor da classificação que a retificação muda, e só enquanto
/// nenhum resultado da classificação tiver sido publicado.
/// </summary>
internal static class MudancaDaOrdemDeAlocacaoNaRetificacao
{
    // Só a versão: com outro código a regra seria outra, e essa mudança continua recusada como a do resto da classificação.
    private const string PonteiroDaVersao = "/classificacao/regraOrdemAlocacao/versao";

    internal static bool Corresponde(AlteracoesDoDocumento.Alteracao alteracao) => alteracao.Ponteiro == PonteiroDaVersao;

    internal static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao) =>
        Corresponde(alteracao) && situacao is { ResultadoDaClassificacaoPublicado: false };

    internal static DomainError? Recusa(AlteracoesDoDocumento.Alteracao alteracao, SituacaoDoPreenchimentoPublicado? situacao) =>
        Corresponde(alteracao) && situacao is { ResultadoDaClassificacaoPublicado: true }
            ? new(RetificacaoErrorCodes.OrdemDeAlocacaoComResultadoDaClassificacaoNaoMuda, "A versão da regra de ordem de alocação só muda enquanto nenhum resultado da classificação, preliminar ou definitivo, tiver sido publicado. Esse resultado já foi publicado: mantenha a regra como está na versão publicada.")
            : null;
}
