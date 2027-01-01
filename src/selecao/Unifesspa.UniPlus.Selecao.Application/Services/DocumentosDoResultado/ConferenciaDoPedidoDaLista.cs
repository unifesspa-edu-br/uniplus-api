namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere o pedido da lista antes de adquirir as travas.</summary>
public sealed class ConferenciaDoPedidoDaLista(
    AcessoAPublicacaoDaChamada acesso, LocalizacaoDaChamada localizacao, LeituraDosCiclosDosItens ciclos,
    LeituraDaListaDaChamada leitura, ConferenciaDaSituacaoDaLista situacao)
    : IConferenciaDoPedido<PedirListaDaChamadaCommand>
{
    async Task<Result<PedidoConferido>> IConferenciaDoPedido<PedirListaDaChamadaCommand>.ConferirAsync(
        PedirListaDaChamadaCommand pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<Guid> fase = await acesso.ExigirAsync(pedido.ProcessoSeletivoId, pedido.ChamadaId, pedido.ProdutoId, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure) return Result<PedidoConferido>.Failure(fase.Error!);
        if (fase.Value != pedido.FaseId) return Result<PedidoConferido>.Failure(ResultadoDaChamadaErrors.NaoEncontrado());
        Result<ChamadaLocalizada> chamada = await localizacao.LocalizarAsync(pedido.ProcessoSeletivoId, pedido.FaseId,
            pedido.ChamadaId, pedido.ProdutoId, instante, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<PedidoConferido>.Failure(chamada.Error!);
        return await ConferirPublicacaoAsync(chamada.Value!, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PedidoConferido>> ConferirPublicacaoAsync(
        ChamadaLocalizada chamada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(chamada.Origem.ProcessoId,
            chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<PedidoConferido>.Failure(lidos.Error!);
        if (chamada.Item.JaPublicado(lidos.Value!, chamada.Chamada.ChamadaId) is not null)
            return Result<PedidoConferido>.Failure(ResultadoDaChamadaErrors.CorrecaoNaoDisponivel());
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(chamada.Origem.ProcessoId, chamada.Item.Identidade.Chave,
            chamada.Item.Ciclo(lidos.Value!, chamada.Chamada.ChamadaId).Numero);
        return await ConferirSituacaoAsync(chamada, item, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PedidoConferido>> ConferirSituacaoAsync(
        ChamadaLocalizada chamada, OcorrenciaDoItemDoEdital item, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoConferidaDaLista> conferida = await situacao.ConferirNoPedidoAsync(chamada, instante, cancellationToken).ConfigureAwait(false);
        if (conferida.IsFailure) return Result<PedidoConferido>.ValidationFailure(conferida.Errors);
        Result<DadosDaOrigem> dados = await leitura.MontarDadosAsync(chamada, instante, Guid.Empty, cancellationToken).ConfigureAwait(false);
        return dados.IsFailure ? Result<PedidoConferido>.ValidationFailure(dados.Errors) : Result<PedidoConferido>.Success(
            new(chamada.Origem.ProcessoId, conferida.Value!.VersaoConfiguracaoId, chamada.Origem.Fase, item,
                new ChamadaDeOrigem(chamada.Chamada.ChamadaId), dados.Value!.ResumoSemAssinantes));
    }
}
