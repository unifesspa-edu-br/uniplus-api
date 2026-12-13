namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;
using Kernel.Tempo;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class PrazoDoFormularioResolver(
    IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs)
{
    public async Task<Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>> PrazosAsync(
        Guid processoId, CancellationToken cancellationToken)
    {
        Result<EnvelopeReidratado> envelope = await VersaoAtualDoProcessoResolver.EnvelopeAtualAsync(processoId, processos, codecs, cancellationToken).ConfigureAwait(false);
        if (envelope.IsFailure)
            return Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>.Failure(envelope.Error!);
        return Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>.Success(PrazosDo(envelope.Value!));
    }

    public static IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo> PrazosDo(EnvelopeReidratado envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(envelope.Configuracao.Cronograma.CronogramaFases);
        return envelope.Configuracao.Coleta.Formularios
            .ToDictionary(f => f.Codigo, f => PrazosDeEnvioDosFormularios.Resolvido(f, cronograma));
    }

    public static DomainError FormularioSemPrazo { get; } =
        new(FormularioProcessoErrorCodes.EnvioForaDoPrazo, "Este formulário não recebe mais envios.");
}
