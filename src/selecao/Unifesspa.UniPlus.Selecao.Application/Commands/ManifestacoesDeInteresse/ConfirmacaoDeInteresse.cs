namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>Confere o prazo da chamada pedida e grava a confirmação da inscrição, uma por chamada.</summary>
public sealed class ConfirmacaoDeInteresse(
    LeituraDaManifestacaoDoCandidato leitura,
    IManifestacoesDeInteresseRepository confirmacoes,
    IPrazosDaManifestacaoDeInteresseRepository prazos,
    IUnitOfWork unitOfWork,
    IResolvedorFusoInstitucional fusos,
    IUserContext usuario,
    TimeProvider relogio)
{
    /// <summary>
    /// A confirmação já gravada volta antes de conferir o prazo: quem confirmou recebe o comprovante mesmo depois do fim.
    /// </summary>
    internal async Task<Result<ManifestacaoDeInteresseRecebida>> ConfirmarAsync(
        Inscricao inscricao, int? numeroDaChamada, CancellationToken cancellationToken)
    {
        Result<NumeroDaChamada> numero = NumeroDaChamada.Criar(numeroDaChamada);
        if (numero.IsFailure)
        {
            return Result<ManifestacaoDeInteresseRecebida>.ValidationFailure([new("numeroDaChamada", numero.Error!)]);
        }

        return await confirmacoes.ObterAsync(inscricao.Id, numero.Value!, cancellationToken).ConfigureAwait(false) is { } existente
            ? Result<ManifestacaoDeInteresseRecebida>.Success(existente)
            : await ConferirEGravarAsync(inscricao, numero.Value!, cancellationToken).ConfigureAwait(false);
    }

    // O relógio é lido uma só vez, em microssegundos, a precisão do banco: a conferência do prazo e o comprovante usam o mesmo instante.
    private async Task<Result<ManifestacaoDeInteresseRecebida>> ConferirEGravarAsync(
        Inscricao inscricao, NumeroDaChamada numero, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<PrazoDaManifestacaoDeInteresse> aberto = await ObterPrazoAbertoAsync(
            inscricao, numero, agora, cancellationToken).ConfigureAwait(false);

        // O pedido repetido que chega junto do fim do prazo relê antes de recusar: o primeiro pode ter gravado nesse intervalo.
        return aberto.IsFailure
            ? await RelerAsync(inscricao.Id, numero, aberto.Error!, cancellationToken).ConfigureAwait(false)
            : await GravarAsync(ManifestacaoDeInteresseRecebida.Registrar(aberto.Value!, inscricao.Id, usuario.UserId!, agora), cancellationToken)
                .ConfigureAwait(false);
    }

    private async Task<Result<PrazoDaManifestacaoDeInteresse>> ObterPrazoAbertoAsync(
        Inscricao inscricao, NumeroDaChamada numero, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PrazoDaManifestacaoDeInteresse? prazo = await prazos
            .ObterVigenteAsync(inscricao.ProcessoSeletivoId, numero, cancellationToken).ConfigureAwait(false);
        return prazo is null
            ? await RecusarSemPrazoAsync(inscricao.ProcessoSeletivoId, agora, cancellationToken).ConfigureAwait(false)
            : await ConferirNoPrazoAsync(inscricao, prazo, agora, cancellationToken).ConfigureAwait(false);
    }

    // Sem prazo não há o que confirmar: a versão vigente diz só qual é a recusa.
    private async Task<Result<PrazoDaManifestacaoDeInteresse>> RecusarSemPrazoAsync(
        Guid processoSeletivoId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<ManifestacaoDeInteresse?> declaracao = await leitura
            .LerDeclaracaoAsync(processoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        return declaracao.IsFailure
            ? Result<PrazoDaManifestacaoDeInteresse>.Failure(declaracao.Error!)
            : Conferir(declaracao.Value, prazo: null, impedidaPelaConvocacao: false, agora);
    }

    private async Task<Result<PrazoDaManifestacaoDeInteresse>> ConferirNoPrazoAsync(
        Inscricao inscricao, PrazoDaManifestacaoDeInteresse prazo, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<IReadOnlySet<Guid>> impedidos = await leitura
            .PrazosImpedidosPelaConvocacaoAsync(inscricao, [prazo], cancellationToken).ConfigureAwait(false);
        return impedidos.IsFailure
            ? Result<PrazoDaManifestacaoDeInteresse>.Failure(impedidos.Error!)
            : Conferir(declaracao: null, prazo, impedidos.Value!.Contains(prazo.Id), agora);
    }

    private Result<PrazoDaManifestacaoDeInteresse> Conferir(
        ManifestacaoDeInteresse? declaracao, PrazoDaManifestacaoDeInteresse? prazo, bool impedidaPelaConvocacao, DateTimeOffset agora)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return fuso.IsFailure
            ? Result<PrazoDaManifestacaoDeInteresse>.Failure(fuso.Error!)
            : ConferenciaDaConfirmacaoDeInteresse.Conferir(declaracao, prazo, impedidaPelaConvocacao, agora, fuso.Value!);
    }

    // Dois pedidos simultâneos chegam aqui, e o índice único recusa o segundo, que devolve a confirmação do primeiro. As
    // alterações são descartadas para a gravação automática que vem depois não repetir a falha (ADR-0119).
    private async Task<Result<ManifestacaoDeInteresseRecebida>> GravarAsync(
        ManifestacaoDeInteresseRecebida nova, CancellationToken cancellationToken)
    {
        confirmacoes.Adicionar(nova);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result<ManifestacaoDeInteresseRecebida>.Success(nova);
        }
        catch (Exception excecao) when (ManifestacaoDeInteresseConstraintViolation.JaConfirmada(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            var semVencedora = new DomainError(ConcorrenciaErrorCodes.Conflito,
                "Outro pedido seu de confirmação chegou ao mesmo tempo. Consulte a situação e, se ainda for preciso, confirme de novo.");
            return await RelerAsync(nova.InscricaoId, nova.NumeroDaChamada, semVencedora, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<Result<ManifestacaoDeInteresseRecebida>> RelerAsync(
        Guid inscricaoId, NumeroDaChamada numero, DomainError recusa, CancellationToken cancellationToken) =>
        await confirmacoes.ObterAsync(inscricaoId, numero, cancellationToken).ConfigureAwait(false) is { } gravada
            ? Result<ManifestacaoDeInteresseRecebida>.Success(gravada)
            : Result<ManifestacaoDeInteresseRecebida>.Failure(recusa);
}
