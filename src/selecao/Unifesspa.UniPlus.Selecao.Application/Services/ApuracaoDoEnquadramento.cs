namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura o enquadramento das condições da regra de homologação sobre as inscrições enviadas, em memória, pela versão do
/// formulário e pelas opções de curso de cada uma. Não grava: o dado calculado que a inscrição ainda não tem volta para quem
/// efetiva a decisão gravá-lo (ADR-0181).
/// </summary>
public sealed class ApuracaoDoEnquadramento(ApuracaoPorVersaoDoFormulario apuracao)
{
    /// <returns>Por inscrição, o enquadramento, ou a recusa do contexto da versão dela, que só impede o enquadramento.</returns>
    internal async Task<Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>> ApurarAsync(
        HomologacaoResolvida homologacao, IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, CancellationToken cancellationToken)
    {
        if (EnquadramentoNaVersaoFixada.DadosCitados(homologacao.Regra).Length == 0) return Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Success(
            inscricoes.ToDictionary(static inscricao => inscricao.Id, _ => Result<EnquadramentoDaInscricao>.Success(EnquadramentoDaInscricao.TodasSeAplicam(homologacao.Regra))));
        return await apuracao.ApurarAsync(homologacao.Ocorrencia.ProcessoSeletivoId, homologacao.Configuracao.NumeroDaVersao, inscricoes,
            contexto => new EnquadramentoNaVersaoFixada(contexto, homologacao.Regra), cancellationToken).ConfigureAwait(false);
    }
}
