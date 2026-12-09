namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que "Minhas inscrições" precisa saber de um processo: o nome divulgado e o motivo de as inscrições não estarem abertas agora.</summary>
/// <param name="Nome">O nome do processo como está divulgado; nulo se ele deixou de ser público.</param>
/// <param name="MotivoDoFechamento">Por que as inscrições estão fechadas no instante da consulta; nulo com as inscrições abertas.</param>
public sealed record SituacaoDoProcessoDaInscricao(string? Nome, MotivoDasInscricoesFechadas? MotivoDoFechamento);

/// <summary>As situações dos processos e as ofertas das versões das inscrições.</summary>
public sealed record LeituraDosProcessosDasInscricoes(
    Dictionary<Guid, SituacaoDoProcessoDaInscricao> Situacoes,
    Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> Ofertas);

/// <summary>
/// Os processos das inscrições de um candidato, lidos uma vez por processo e no mesmo instante: o período vem do processo, e
/// as ofertas de curso, da versão em que cada inscrição está, nunca da vigente. Processo sem versão divulgada legível, ou sem
/// período, conta como fechado: nada a oferecer, e o motivo diz qual dos casos foi.
/// </summary>
public sealed partial class ProcessosDasInscricoes
{
    private readonly ICertameDivulgadoRepository _certameDivulgadoRepository;
    private readonly IProcessoSeletivoRepository _processos;
    private readonly IRegistroCodecsEnvelope _registro;
    private readonly PeriodoDaInscricaoResolver _periodo;
    private readonly ContextoDaVersaoFixadaResolver _contexto;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProcessosDasInscricoes> _logger;

    public ProcessosDasInscricoes(
        ICertameDivulgadoRepository certameDivulgadoRepository,
        IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope registro,
        PeriodoDaInscricaoResolver periodo,
        ContextoDaVersaoFixadaResolver contexto,
        TimeProvider timeProvider,
        ILogger<ProcessosDasInscricoes> logger)
    {
        _certameDivulgadoRepository = certameDivulgadoRepository ?? throw new ArgumentNullException(nameof(certameDivulgadoRepository));
        _processos = processos ?? throw new ArgumentNullException(nameof(processos));
        _registro = registro ?? throw new ArgumentNullException(nameof(registro));
        _periodo = periodo ?? throw new ArgumentNullException(nameof(periodo));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Usa um só instante e preserva as ofertas da versão de cada inscrição, mesmo que outra versão seja a vigente.</summary>
    public async Task<LeituraDosProcessosDasInscricoes> LerAsync(
        IEnumerable<InscricaoNaListaDoDono> inscricoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricoes);
        IGrouping<Guid, InscricaoNaListaDoDono>[] grupos = inscricoes.GroupBy(static i => i.ProcessoSeletivoId).ToArray();
        DateTimeOffset instante = _timeProvider.GetUtcNow();
        Dictionary<Guid, string> nomes = await _certameDivulgadoRepository.ObterNomesAsync([.. grupos.Select(static g => g.Key)], cancellationToken).ConfigureAwait(false);
        List<LeituraDoProcesso> leituras = [];
        foreach (IGrouping<Guid, InscricaoNaListaDoDono> grupo in grupos)
        {
            leituras.Add(await LerProcessoAsync(grupo, nomes.GetValueOrDefault(grupo.Key), instante, cancellationToken).ConfigureAwait(false));
        }
        return await ReunirAsync(leituras, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LeituraDosProcessosDasInscricoes> ReunirAsync(List<LeituraDoProcesso> leituras, CancellationToken cancellationToken)
    {
        Dictionary<Guid, SituacaoDoProcessoDaInscricao> situacoes = leituras.ToDictionary(static l => l.ProcessoId, static l => l.Situacao);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertas = await _contexto.OfertasDasVersoesAsync(
            leituras.SelectMany(static l => l.VersoesAnteriores), cancellationToken).ConfigureAwait(false);
        foreach (LeituraDoProcesso leitura in leituras.Where(static l => l.VersaoAtualId.HasValue && l.OfertasAtuais is not null))
        {
            ofertas[(leitura.ProcessoId, leitura.VersaoAtualId!.Value)] = leitura.OfertasAtuais!;
        }
        return new LeituraDosProcessosDasInscricoes(situacoes, ofertas);
    }

    private async Task<LeituraDoProcesso> LerProcessoAsync(
        IGrouping<Guid, InscricaoNaListaDoDono> inscricoes, string? nome, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> atual = await VersaoAtualDoProcessoResolver.ResolverAsync(inscricoes.Key, _processos, cancellationToken).ConfigureAwait(false);
        Result<EnvelopeReidratado> envelope = atual.IsFailure
            ? Result<EnvelopeReidratado>.Failure(atual.Error!) : ContextoDaVersaoFixadaResolver.Reidratar(atual.Value!, _registro);
        InscricoesFechadas? fechadas = _periodo.Conferir(envelope, instante);
        if (fechadas?.Motivo == MotivoDasInscricoesFechadas.PeriodoNaoConfirmado)
        {
            LogPeriodoNaoConfirmado(_logger, inscricoes.Key, fechadas.Recusa.Code);
        }
        Guid? atualId = atual.IsSuccess ? atual.Value!.Id : null;
        return new LeituraDoProcesso(inscricoes.Key, new SituacaoDoProcessoDaInscricao(nome, fechadas?.Motivo), atualId,
            envelope.IsSuccess ? ContextoDaVersaoFixadaResolver.OfertasDaVersao(envelope.Value!.Configuracao) : null,
            [.. inscricoes.Where(i => i.VersaoFormularioId != atualId).Select(i => (i.ProcessoSeletivoId, i.VersaoFormularioId))]);
    }

    private sealed record LeituraDoProcesso(
        Guid ProcessoId, SituacaoDoProcessoDaInscricao Situacao, Guid? VersaoAtualId,
        IReadOnlyList<OfertaDeCursoCertameDto>? OfertasAtuais, IReadOnlyList<(Guid ProcessoSeletivoId, Guid VersaoFormularioId)> VersoesAnteriores);

    [LoggerMessage(Level = LogLevel.Warning, Message = "O período de inscrição do processo {ProcessoSeletivoId} não pôde ser confirmado para a lista de inscrições do candidato. Código do erro: {CodigoDoErro}.")]
    private static partial void LogPeriodoNaoConfirmado(ILogger logger, Guid processoSeletivoId, string codigoDoErro);
}
