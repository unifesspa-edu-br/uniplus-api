namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

internal static class RecusasDaRegraNaApuracao
{
    internal static Result<Guid?> Conferir(HomologacaoResolvida homologacao)
    {
        ArgumentNullException.ThrowIfNull(homologacao);
        EtapaProcesso[] etapas = [.. homologacao.Configuracao.Configuracao.Avaliacao.Etapas.Where(static etapa => etapa.DeclaraNotaDoEnem)];
        List<FieldError> recusas = [.. CondicoesDoInepSemEtapa(homologacao, etapas.Length)];
        return recusas.Count > 0 ? Result<Guid?>.ValidationFailure(recusas)
            : Result<Guid?>.Success(homologacao.Regra.TemConfirmacaoDoInep ? etapas[0].Id : null);
    }

    private static IEnumerable<FieldError> CondicoesDoInepSemEtapa(HomologacaoResolvida homologacao, int quantidadeDeEtapas) =>
        quantidadeDeEtapas > 0 ? [] : homologacao.Regra.CondicoesDoInep()
            .Select(item => RecusaDaConfirmacaoDoInepSemNotaDoEnem.Criar(
                homologacao.PosicaoDaFase, homologacao.Fase.Citacao, item.Alternativa, item.Posicao));
}
