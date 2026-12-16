namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class LeituraDaGradeDoProcesso(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    public async Task<Result<GradeDeInscricoesDoProcesso>> LerAsync(
        Guid processoSeletivoId, EstadoDoProcesso estado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(estado);
        if (estado.SemVersaoPublicada)
            return await LerRascunhoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        Result<EnvelopeReidratado> envelope = await VersaoAtualDoProcessoResolver
            .EnvelopeAtualAsync(processoSeletivoId, processos, codecs, cancellationToken).ConfigureAwait(false);
        return envelope.IsFailure
            ? Result<GradeDeInscricoesDoProcesso>.Failure(envelope.Error!)
            : Result<GradeDeInscricoesDoProcesso>.Success(GradeDeInscricoesDaConfiguracao.De(envelope.Value!.Configuracao.Vagas));
    }

    private async Task<Result<GradeDeInscricoesDoProcesso>> LerRascunhoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        ProcessoSeletivo? processo = await processos.ObterComConfiguracaoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return processo is null
            ? Result<GradeDeInscricoesDoProcesso>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<GradeDeInscricoesDoProcesso>.Success(GradeDeInscricoesDaConfiguracao.De(processo.Declaracao().Vagas));
    }
}
