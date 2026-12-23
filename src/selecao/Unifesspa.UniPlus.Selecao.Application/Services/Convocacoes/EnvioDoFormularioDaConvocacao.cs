namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// Envia um formulário de convocação, na primeira vez ou de novo. Tudo se confere antes de avançar a revisão da inscrição, e só
/// depois se grava: de dois envios simultâneos, o segundo é recusado sem ter mudado nada.
/// </summary>
public sealed class EnvioDoFormularioDaConvocacao(
    ConferenciaDoEnvioDaConvocacao conferencia,
    IInscricaoRepository inscricoes,
    IAvaliacoesDaConvocacaoRepository avaliacoes,
    RegistroDoEnvioDaConvocacao registro)
{
    public async Task<Result<EnvioRegistrado>> EnviarAsync(
        FormularioDeUmaConvocacao pedido, RascunhoDaConvocacaoRequest recebido, PrecondicaoIfMatch precondicao,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(recebido);
        // Depois do processo e antes do relógio e da revisão da inscrição: a mesma ordem de quem atribui ou decide sobre o cadastro.
        await avaliacoes.TravarDaInscricaoParaLeituraAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        if (pedido.Revisao.Conferir(precondicao) is { } desatualizado)
        {
            return Result<EnvioRegistrado>.Failure(desatualizado);
        }

        Result<EnvioConferidoDaConvocacao> conferido = await conferencia
            .ConferirAsync(pedido, recebido, userContext, cancellationToken).ConfigureAwait(false);
        return conferido.IsFailure
            ? Result<EnvioRegistrado>.ValidationFailure(conferido.Errors)
            : await RegistrarAsync(pedido, conferido.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioRegistrado>> RegistrarAsync(
        FormularioDeUmaConvocacao pedido, EnvioConferidoDaConvocacao conferido, CancellationToken cancellationToken) =>
        await inscricoes.TentarAvancarRevisaoAsync(
            pedido.Inscricao.Id, pedido.Revisao.Revisao, apenasRascunho: false, cancellationToken).ConfigureAwait(false)
            ? await registro.RegistrarAsync(conferido, cancellationToken).ConfigureAwait(false)
            : Result<EnvioRegistrado>.Failure(PreenchimentoAlterado.PorOutraOperacao);
}
