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
    IRegistroCodecsEnvelope codecs, IResolvedorFusoInstitucional fusos)
{
    public async Task<Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>> PrazosAsync(
        Guid processoId, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = await VersaoAtualDoProcessoResolver.ResolverAsync(processoId, processos, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure)
            return Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>.Failure(versao.Error!);
        Result<EnvelopeReidratado> envelope = ContextoDaVersaoFixadaResolver.Reidratar(versao.Value!, codecs);
        if (envelope.IsFailure)
            return Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>.Failure(envelope.Error!);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(envelope.Value!.Configuracao.Cronograma.CronogramaFases);
        IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo> prazos = envelope.Value.Configuracao.Coleta.Formularios
            .ToDictionary(f => f.Codigo, f => PrazosDeEnvioDosFormularios.Resolvido(f, cronograma));
        return Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>>.Success(prazos);
    }

    public async Task<DomainError?> ConferirAsync(Guid processoId, CodigoDoFormulario codigo, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await PrazosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (prazos.IsFailure)
            return prazos.Error;
        if (!prazos.Value!.TryGetValue(codigo, out JanelaDeTempo? prazo))
            return new DomainError(FormularioProcessoErrorCodes.EnvioForaDoPrazo, "Este formulário não recebe mais envios.");
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return fuso.IsFailure ? fuso.Error : PrazosDeEnvioDosFormularios.RecusaDoEnvio(prazo, agora, fuso.Value!);
    }
}
