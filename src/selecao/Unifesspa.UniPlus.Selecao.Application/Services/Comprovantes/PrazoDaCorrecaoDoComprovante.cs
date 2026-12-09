namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class PrazoDaCorrecaoDoComprovante
{
    private readonly IProcessoSeletivoRepository _processoSeletivoRepository;
    private readonly IRegistroCodecsEnvelope _registroCodecs;
    private readonly IResolvedorFusoInstitucional _resolvedorFuso;
    private readonly TimeProvider _timeProvider;

    public PrazoDaCorrecaoDoComprovante(
        IProcessoSeletivoRepository processoSeletivoRepository,
        IRegistroCodecsEnvelope registroCodecs,
        IResolvedorFusoInstitucional resolvedorFuso,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(registroCodecs);
        ArgumentNullException.ThrowIfNull(resolvedorFuso);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _processoSeletivoRepository = processoSeletivoRepository;
        _registroCodecs = registroCodecs;
        _resolvedorFuso = resolvedorFuso;
        _timeProvider = timeProvider;
    }

    /// <summary>O prazo da correção da inscrição, ou nulo quando o comprovante não é o que vale, a inscrição está cancelada ou a janela não se lê.</summary>
    public async Task<PrazoDaCorrecaoDto?> LerAsync(Inscricao inscricao, bool vale, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);

        if (!vale || inscricao.Estado.Situacao == SituacaoInscricao.Cancelada)
        {
            return null;
        }

        VersaoConfiguracao? versao = await _processoSeletivoRepository
            .ObterVersaoAtualAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return versao is null ? null : PrazoDaVersao(inscricao, versao);
    }

    private PrazoDaCorrecaoDto? PrazoDaVersao(Inscricao inscricao, VersaoConfiguracao versao)
    {
        Result<JanelaDaInscricao> janela = PeriodoDaInscricaoResolver.JanelaDa(versao, _registroCodecs);
        return janela.IsFailure ? null : Prazo(inscricao, janela.Value!);
    }

    private PrazoDaCorrecaoDto? Prazo(Inscricao inscricao, JanelaDaInscricao janela)
    {
        Result<TimeZoneInfo> fuso = _resolvedorFuso.Resolver();
        if (fuso.IsFailure)
        {
            return null;
        }

        bool inscricoesAbertas = janela.Conferir(_timeProvider.GetUtcNow(), fuso.Value!) is null;

        return new PrazoDaCorrecaoDto(janela.Fim, FusoHorarioDto.Institucional, inscricao.Estado.AcoesPermitidas(inscricoesAbertas).PodeCorrigir);
    }
}
