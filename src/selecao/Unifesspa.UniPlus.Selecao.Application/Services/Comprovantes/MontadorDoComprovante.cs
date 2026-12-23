namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Reúne o que o comprovante da inscrição precisa fora do próprio comprovante, a versão fixada, o processo, o prazo da correção
/// e o cancelamento, e o monta. A versão fixada é a que o primeiro envio congelou: o texto do documento não acompanha a
/// retificação do edital.
/// </summary>
public sealed class MontadorDoComprovante
{
    private readonly IProcessoSeletivoRepository _processoSeletivoRepository;
    private readonly IRegistroCodecsEnvelope _registroCodecs;
    private readonly PrazoDaCorrecaoDaInscricao _prazoDaCorrecao;
    private readonly CancelamentoDoComprovante _cancelamento;

    public MontadorDoComprovante(
        IProcessoSeletivoRepository processoSeletivoRepository,
        IRegistroCodecsEnvelope registroCodecs,
        PrazoDaCorrecaoDaInscricao prazoDaCorrecao,
        CancelamentoDoComprovante cancelamento)
    {
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(registroCodecs);
        ArgumentNullException.ThrowIfNull(prazoDaCorrecao);
        ArgumentNullException.ThrowIfNull(cancelamento);

        _processoSeletivoRepository = processoSeletivoRepository;
        _registroCodecs = registroCodecs;
        _prazoDaCorrecao = prazoDaCorrecao;
        _cancelamento = cancelamento;
    }

    public async Task<Result<ComprovanteDaInscricaoDto>> MontarAsync(
        Inscricao inscricao, ComprovanteNaPosicao posicao, VisaoDoComprovante visao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(posicao);

        Result<EnvelopeReidratado> envelope = await EnvelopeFixadoAsync(inscricao, cancellationToken).ConfigureAwait(false);
        Result<CancelamentoNoComprovanteDto?> cancelamento = _cancelamento.Ler(inscricao);
        if (envelope.IsFailure || cancelamento.IsFailure)
        {
            return Result<ComprovanteDaInscricaoDto>.Failure((envelope.Error ?? cancelamento.Error)!);
        }

        return Result<ComprovanteDaInscricaoDto>.Success(ComprovanteDoTitular.Montar(
            await InsumosAsync(inscricao, posicao, envelope.Value!, cancelamento.Value, visao, cancellationToken).ConfigureAwait(false)));
    }

    private async Task<InsumosDoComprovante> InsumosAsync(
        Inscricao inscricao, ComprovanteNaPosicao posicao, EnvelopeReidratado envelope, CancelamentoNoComprovanteDto? cancelamento, VisaoDoComprovante visao, CancellationToken cancellationToken)
    {
        ProcessoNoComprovanteDto processo = await ProcessoDoComprovante
            .LerAsync(_processoSeletivoRepository, inscricao.ProcessoSeletivoId, envelope, cancellationToken).ConfigureAwait(false);
        PrazoDaCorrecaoDto? prazo = await _prazoDaCorrecao.LerAsync(inscricao, posicao.Vale, cancellationToken).ConfigureAwait(false);

        return new InsumosDoComprovante(inscricao, posicao, envelope, processo, visao, prazo, cancelamento);
    }

    private async Task<Result<EnvelopeReidratado>> EnvelopeFixadoAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = await VersaoFixadaDaInscricaoResolver
            .ResolverAsync(inscricao.Formulario.VersaoFormularioId, inscricao.ProcessoSeletivoId, _processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);

        return versao.IsFailure
            ? Result<EnvelopeReidratado>.Failure(versao.Error!)
            : ContextoDaVersaoFixadaResolver.Reidratar(versao.Value!, _registroCodecs);
    }
}
