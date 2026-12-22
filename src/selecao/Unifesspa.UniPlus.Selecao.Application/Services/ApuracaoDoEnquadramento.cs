namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura o enquadramento das condições da regra de homologação sobre as inscrições enviadas, em memória, a partir só das
/// respostas de que ele depende. Não grava: o dado calculado que a inscrição ainda não tem volta para quem efetiva a decisão
/// gravá-lo (ADR-0181).
/// </summary>
public sealed class ApuracaoDoEnquadramento(ResolucaoDosDadosDasInscricoes resolucao)
{
    /// <returns>Por inscrição, o enquadramento, ou a recusa do contexto da versão dela, que só impede o enquadramento.</returns>
    internal async Task<Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>> ApurarAsync(
        HomologacaoResolvida homologacao, IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, CancellationToken cancellationToken)
    {
        string[] citados = EnquadramentoDaInscricao.DadosCitados(homologacao.Regra);
        if (citados.Length == 0) return Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Success(
            inscricoes.ToDictionary(static inscricao => inscricao.Id, _ => Result<EnquadramentoDaInscricao>.Success(EnquadramentoDaInscricao.TodasSeAplicam(homologacao.Regra))));
        PedidoDeDadosDasInscricoes pedido = new(homologacao.Ocorrencia.ProcessoSeletivoId, homologacao.Configuracao.NumeroDaVersao, citados, [.. inscricoes.Select(NaVersaoFixada)]);
        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> resolvidos = await resolucao.ResolverAsync(pedido, cancellationToken).ConfigureAwait(false);
        return resolvidos.IsFailure ? Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Failure(resolvidos.Error!)
            : Result<Dictionary<Guid, Result<EnquadramentoDaInscricao>>>.Success(resolvidos.Value!.ToDictionary(static r => r.Key, r => Enquadrar(homologacao.Regra, r.Value)));
    }

    private static InscricaoNaVersaoFixada NaVersaoFixada(ResumoDaInscricaoDoProcesso inscricao) =>
        new(inscricao.Id, inscricao.VersaoFormularioId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId, inscricao.EnviadaEm);

    private static Result<EnquadramentoDaInscricao> Enquadrar(RegraDeHomologacaoDasInscricoes regra, Result<DadosResolvidosDaInscricao> resolvidos) =>
        resolvidos.IsFailure ? Result<EnquadramentoDaInscricao>.Failure(resolvidos.Error!)
            : Result<EnquadramentoDaInscricao>.Success(EnquadramentoDaInscricao.De(regra, resolvidos.Value!));
}
