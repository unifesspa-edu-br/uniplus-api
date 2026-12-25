namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Contracts;

using Domain.Entities;
using Domain.ValueObjects;

using ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;

internal sealed class AtoDaChamada(
    ConferenciaDoPedidoDoAto pedidos,
    ConferenciaDoItemDaConvocacao itens,
    PublicacaoDoAtoDoProcesso publicacao) : IAtoDaChamada
{
    public async Task<Result<IReadOnlyList<FieldError>>> ConferirAsync(
        PedidoDoAtoDaChamada pedido, CancellationToken cancellationToken = default)
    {
        AtoPreparado preparado = await PrepararAsync(pedido, null, cancellationToken).ConfigureAwait(false);

        return preparado.FalhaDoInstante is { } falha
            ? Result<IReadOnlyList<FieldError>>.Failure(falha)
            : Result<IReadOnlyList<FieldError>>.Success(preparado.Ato.Errors);
    }

    public async Task<Result<IReadOnlyList<object>>> RegistrarAsync(
        PedidoDoAtoDaChamada pedido, Guid chamadaId, Guid versaoConfiguracaoId, CancellationToken cancellationToken = default)
    {
        AtoPreparado preparado = await PrepararAsync(pedido, new(chamadaId, versaoConfiguracaoId), cancellationToken).ConfigureAwait(false);

        return preparado.Ato.IsFailure
            ? Result<IReadOnlyList<object>>.ValidationFailure(preparado.Ato.Errors)
            : await RegistrarAsync(preparado.Ato.Value!, cancellationToken).ConfigureAwait(false);
    }

    public DomainError? TraduzirConflitoDaGravacao(Exception excecao) => publicacao.TraduzirConflitoDaChamada(excecao);

    private async Task<Result<IReadOnlyList<object>>> RegistrarAsync(AtoAPublicar ato, CancellationToken cancellationToken)
    {
        Result<AtoDoProcesso> registrado = await publicacao.RegistrarSemGravarAsync(ato, cancellationToken).ConfigureAwait(false);

        return registrado.IsFailure
            ? Result<IReadOnlyList<object>>.ValidationFailure(registrado.Errors)
            : Result<IReadOnlyList<object>>.Success(
                [new CopiarDocumentosDoAtoAoAcervo(ato.Dados.ProcessoSeletivoId, registrado.Value!.Id)]);
    }

    // Só o registro conhece a chamada: a conferência monta o ato sem o contexto e não o usa.
    private async Task<AtoPreparado> PrepararAsync(
        PedidoDoAtoDaChamada pedido, ContextoDaPublicacao? contexto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        DadosDoAtoDaChamada dados = new(pedido);
        PedidoDoAtoConferido conferido = await pedidos
            .ConferirAsync(dados, dados.RecusasDaForma(), pedido.FaseId, cancellationToken).ConfigureAwait(false);
        Result<ItemDaConvocacaoConferido>? item = conferido.Estado is { } estado
            ? await itens.ConferirAsync(pedido.ProcessoSeletivoId, pedido.FaseId, estado.Instante, cancellationToken).ConfigureAwait(false)
            : null;

        return new(conferido.FalhaDoInstante, conferido.Reunir(item?.Errors ?? [], [], () => Montar(conferido, item!.Value!, contexto)));
    }

    // Cada chamada publica o item pela primeira vez: a convocação de uma não substitui a de outra.
    private static AtoAPublicar Montar(PedidoDoAtoConferido pedido, ItemDaConvocacaoConferido item, ContextoDaPublicacao? contexto)
    {
        AtoAPublicar ato = pedido.Ato(
            item.Tipo, PublicacaoDoItemDoEdital.Original(item.Item, PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: contexto));

        return ato with { Orgao = item.Orgao };
    }

    /// <summary>O ato, ou as recusas dele; a falha do instante vem também à parte, porque é do servidor, e não do pedido.</summary>
    private sealed record AtoPreparado(DomainError? FalhaDoInstante, Result<AtoAPublicar> Ato);
}
