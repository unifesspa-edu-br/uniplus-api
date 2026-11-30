namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class PrazoDoFormularioResolver(
    ICertameDivulgadoRepository certames, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs, IResolvedorFusoInstitucional fusos)
{
    public async Task<DomainError?> ConferirAsync(Guid processoId, CodigoDoFormulario codigo, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<VersaoDivulgada> divulgada = await VersaoDivulgadaResolver.ResolverAsync(processoId, certames, processos, cancellationToken).ConfigureAwait(false);
        if (divulgada.IsFailure)
            return divulgada.Error;
        Result<EnvelopeReidratado> envelope = ContextoDaVersaoFixadaResolver.Reidratar(divulgada.Value!.Versao, codecs);
        return envelope.IsFailure ? envelope.Error : Conferir(envelope.Value!, codigo, agora);
    }

    private DomainError? Conferir(EnvelopeReidratado envelope, CodigoDoFormulario codigo, DateTimeOffset agora)
    {
        FormularioProcesso? formulario = envelope.Configuracao.Coleta.Formularios.FirstOrDefault(f => f.Codigo == codigo);
        if (formulario is null)
            return new DomainError(FormularioProcessoErrorCodes.EnvioForaDoPrazo, "Este formulário não recebe mais envios.");
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return fuso.IsFailure ? fuso.Error : PrazosDeEnvioDosFormularios.RecusaDoEnvio(formulario,
            CronogramaDoProcesso.Do(envelope.Configuracao.Cronograma.CronogramaFases), agora, fuso.Value!);
    }
}
