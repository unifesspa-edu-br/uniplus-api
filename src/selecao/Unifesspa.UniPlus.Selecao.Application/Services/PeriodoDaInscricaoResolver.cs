namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class PeriodoDaInscricaoResolver(

    IProcessoSeletivoRepository processoSeletivoRepository,
    IRegistroCodecsEnvelope registroCodecs,
    IResolvedorFusoInstitucional resolvedorFuso)
{
    public async Task<InscricoesFechadas?> ConferirAsync(Guid processoSeletivoId,
        DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> atual = await VersaoAtualDoProcessoResolver
            .ResolverAsync(processoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        return atual.IsFailure
            ? PeriodoNaoConfirmado(atual.Error!)
            : Conferir(atual.Value!, instante);
    }

    public InscricoesFechadas? Conferir(VersaoConfiguracao versaoAtual,
        DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(resolvedorFuso);

        Result<EnvelopeReidratado> reidratado = ContextoDaVersaoFixadaResolver.Reidratar(versaoAtual, registroCodecs);
        return Conferir(reidratado, instante);
    }

    public InscricoesFechadas? Conferir(Result<EnvelopeReidratado> reidratado, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(reidratado);
        return reidratado.IsFailure ? PeriodoNaoConfirmado(reidratado.Error!) : Conferir(reidratado.Value!, instante);
    }

    public InscricoesFechadas? Conferir(EnvelopeReidratado envelope, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        Result<JanelaDaInscricao> janela = JanelaDaInscricao.Da(envelope.Configuracao, envelope.Dados);
        if (janela.IsFailure)
        {
            return new InscricoesFechadas(MotivoDasInscricoesFechadas.ProcessoSemInscricao, janela.Error!);
        }

        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        return fuso.IsFailure
            ? PeriodoNaoConfirmado(fuso.Error!)
            : janela.Value!.Conferir(instante, fuso.Value!);
    }

    private static InscricoesFechadas PeriodoNaoConfirmado(DomainError recusa) =>
        new(MotivoDasInscricoesFechadas.PeriodoNaoConfirmado, recusa);

    public static Result<JanelaDaInscricao> JanelaDa(VersaoConfiguracao versaoAtual, IRegistroCodecsEnvelope registroCodecs)
    {
        ArgumentNullException.ThrowIfNull(versaoAtual);
        ArgumentNullException.ThrowIfNull(registroCodecs);

        Result<EnvelopeReidratado> reidratado = ContextoDaVersaoFixadaResolver.Reidratar(versaoAtual, registroCodecs);

        return reidratado.IsFailure
            ? Result<JanelaDaInscricao>.Failure(reidratado.Error!)
            : JanelaDaInscricao.Da(reidratado.Value!.Configuracao, reidratado.Value!.Dados);
    }
}
