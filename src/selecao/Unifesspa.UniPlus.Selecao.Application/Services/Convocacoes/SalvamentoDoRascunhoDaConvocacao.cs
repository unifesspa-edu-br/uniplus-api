namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Guarda o rascunho de um formulário de convocação. Tudo se confere antes de avançar a revisão da inscrição, e as linhas
/// atuais só se leem depois: quem chega por último numa gravação simultânea é recusado sem ter mudado nada.
/// </summary>
public sealed class SalvamentoDoRascunhoDaConvocacao(
    ConferenciaDoRascunhoDaConvocacao conferencia, IInscricaoRepository inscricoes,
    IPreenchimentoDaConvocacaoRepository preenchimentos, IUnitOfWork unitOfWork)
{
    /// <returns>O mesmo formulário no estado que a gravação deixou.</returns>
    public async Task<Result<FormularioDeUmaConvocacao>> SalvarAsync(
        FormularioDeUmaConvocacao pedido, RascunhoDaConvocacaoRequest recebido, PrecondicaoIfMatch precondicao,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        if (pedido.Revisao.Conferir(precondicao) is { } desatualizado)
        {
            return Result<FormularioDeUmaConvocacao>.Failure(desatualizado);
        }

        Result<PreenchimentoDaConvocacao> conferido = await conferencia
            .ConferirAsync(pedido, recebido, userContext, cancellationToken).ConfigureAwait(false);
        return conferido.IsFailure
            ? Result<FormularioDeUmaConvocacao>.ValidationFailure(conferido.Errors)
            : await GravarAsync(pedido, conferido.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<FormularioDeUmaConvocacao>> GravarAsync(
        FormularioDeUmaConvocacao pedido, PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken)
    {
        int revisaoLida = pedido.Revisao.Revisao;
        if (!await inscricoes.TentarAvancarRevisaoAsync(pedido.Inscricao.Id, revisaoLida, apenasRascunho: false, cancellationToken).ConfigureAwait(false))
        {
            return Result<FormularioDeUmaConvocacao>.Failure(new DomainError(InscricaoErrorCodes.ConflitoDeConcorrencia,
                "Esta inscrição foi alterada por outra operação. Recarregue o formulário e tente de novo."));
        }

        await preenchimentos.GravarRascunhoAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<FormularioDeUmaConvocacao>.Success(
            pedido with { Revisao = pedido.Revisao with { Revisao = revisaoLida + 1 } });
    }
}
