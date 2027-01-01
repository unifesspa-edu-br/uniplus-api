namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>A origem do documento do resultado de uma chamada.</summary>
public sealed class OrigemDaListaDaChamada(
    IProcessoSeletivoRepository processos, LeituraDaListaDaChamada leitura, ConferenciaDaSituacaoDaLista situacao,
    LeituraDosCiclosDosItens ciclos, TimeProvider relogio) : IOrigemDoDocumento
{
    Task IOrigemDoDocumento.TravarPedidoAsync(Guid processoId, CancellationToken cancellationToken) =>
        processos.TravarParaCalcularAClassificacaoAsync(processoId, cancellationToken);

    Task IOrigemDoDocumento.TravarFimAsync(Guid processoId, CancellationToken cancellationToken) =>
        processos.TravarParaMudarAInscricaoAsync(processoId, cancellationToken);

    Task<Result<DadosDaOrigem>> IOrigemDoDocumento.LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken) =>
        leitura.LerAsync(documento, relogio.GetUtcNow(), cancellationToken);

    async Task<bool> IOrigemDoDocumento.ContinuaAtualAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        Result<DadosDaOrigem> lidos = await leitura.LerAsync(documento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return lidos.IsSuccess && ResumoDoDocumento.ComAssinantes(lidos.Value!.ResumoSemAssinantes, documento.AssinantesGravados().Aptos)
            == documento.ResumoDosDados;
    }

    async Task<Result<AssinantesDaEmissao>> IOrigemDoDocumento.ReconferirAsync(
        PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ChamadaLocalizada> chamada = await leitura.LocalizarAsync(pedido.ProcessoId, ((ChamadaDeOrigem)pedido.Origem).ChamadaId,
            pedido.Item.ItemDoEdital, instante, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<AssinantesDaEmissao>.Failure(chamada.Error!);
        Result naoPublicado = await ConferirNaoPublicadoAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
        if (naoPublicado.IsFailure) return Result<AssinantesDaEmissao>.Failure(naoPublicado.Error!);
        return await situacao.ReconferirAsync(chamada.Value!, pedido.VersaoConfiguracaoId, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirNaoPublicadoAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos
            .LerAsync(chamada.Origem.ProcessoId, chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result.Failure(lidos.Error!);
        return chamada.Item.JaPublicado(lidos.Value!, chamada.Chamada.ChamadaId) is not null
            ? Result.Failure(ResultadoDaChamadaErrors.CorrecaoNaoDisponivel()) : Result.Success();
    }
}
