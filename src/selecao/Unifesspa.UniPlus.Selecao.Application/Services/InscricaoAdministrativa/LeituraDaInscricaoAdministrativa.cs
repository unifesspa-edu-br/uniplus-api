namespace Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As leituras da consulta administrativa da inscrição: o vínculo, que se lê sem decifrar nada; o envelope da versão que
/// o primeiro envio fixou, e não a divulgada depois; e o conteúdo da inscrição, lido só depois de decidido o acesso.
/// </summary>
public sealed class LeituraDaInscricaoAdministrativa
{
    private readonly IProcessoSeletivoRepository _processos;
    private readonly IInscricaoRepository _inscricoes;
    private readonly ILeituraDaInscricaoComEnvios _leitura;
    private readonly IRegistroCodecsEnvelope _registroCodecs;
    private readonly LeituraDosRegistrosDaInscricao _registros;

    public LeituraDaInscricaoAdministrativa(
        IProcessoSeletivoRepository processos, IInscricaoRepository inscricoes,
        IRegistroCodecsEnvelope registroCodecs, LeituraDosRegistrosDaInscricao registros, ILeituraDaInscricaoComEnvios leitura)
    {
        _processos = processos ?? throw new ArgumentNullException(nameof(processos));
        _inscricoes = inscricoes ?? throw new ArgumentNullException(nameof(inscricoes));
        _leitura = leitura ?? throw new ArgumentNullException(nameof(leitura));
        _registroCodecs = registroCodecs ?? throw new ArgumentNullException(nameof(registroCodecs));
        _registros = registros ?? throw new ArgumentNullException(nameof(registros));
    }

    /// <summary>Confere o vínculo da inscrição com o processo, sem decidir acesso nem decifrar nada.</summary>
    public Task<ConferenciaDoVinculo> ConferirVinculoAsync(Guid processoId, Guid inscricaoId, CancellationToken cancellationToken) =>
        AcessoAInscricao.ConferirVinculoAsync(_processos, _inscricoes, processoId, inscricaoId, cancellationToken);

    /// <summary>O envelope reidratado da versão fixada pela inscrição; falha quando a versão não existe mais ou não se reidrata.</summary>
    public async Task<Result<EnvelopeReidratado>> EnvelopeFixadoAsync(VinculoDaInscricao vinculo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(vinculo);

        Result<VersaoConfiguracao> versao = await VersaoFixadaDaInscricaoResolver
            .ResolverAsync(vinculo.VersaoFormularioId, vinculo.ProcessoSeletivoId, _processos, cancellationToken)
            .ConfigureAwait(false);

        return versao.IsFailure
            ? Result<EnvelopeReidratado>.Failure(versao.Error!)
            : ContextoDaVersaoFixadaResolver.Reidratar(versao.Value!, _registroCodecs);
    }

    /// <summary>
    /// O conteúdo da inscrição; nulo quando ela deixou de existir entre a conferência do vínculo e a leitura.
    /// </summary>
    public async Task<ConteudoDaInscricao?> LerAsync(
        Guid inscricaoId, EnvelopeReidratado envelope, IReadOnlyCollection<string> codigosDeRespostaOmitidos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)? leitura = await _leitura.ObterComEnviosAsync(inscricaoId, codigosDeRespostaOmitidos, cancellationToken).ConfigureAwait(false);

        return leitura is null
            ? null
            : await _registros.LerAsync(leitura.Value.Inscricao, envelope, leitura.Value.FormulariosEnviados, cancellationToken).ConfigureAwait(false);
    }

}

/// <summary>O que se leu da inscrição depois de decidido o acesso.</summary>
/// <param name="Inscricao">A inscrição com as respostas já decifradas.</param>
/// <param name="Envelope">O envelope da versão fixada pela inscrição, com que as respostas e os arquivos se leem.</param>
/// <param name="Arquivos">Os metadados dos arquivos confirmados, sem o conteúdo.</param>
/// <param name="PrimeiroEnvio">O instante do primeiro envio; nulo quando não houve envio.</param>
/// <param name="NumeroDoUltimoComprovante">O número do último comprovante emitido; nulo quando não há nenhum.</param>
public sealed record ConteudoDaInscricao(
    Inscricao Inscricao,
    EnvelopeReidratado Envelope,
    IReadOnlyList<ArquivoAdministrativoDto> Arquivos,
    DateTimeOffset? PrimeiroEnvio,
    int? NumeroDoUltimoComprovante)
{
    public IReadOnlyList<EnvioDeFormulario> FormulariosEnviados { get; init; } = [];
}
