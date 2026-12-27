namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A origem do documento do resultado que sai de um cálculo da classificação.</summary>
public sealed class OrigemDoCalculoDaClassificacao(
    IProcessoSeletivoRepository processos, ConferenciaDoPedidoDoDocumento conferencia, LeituraDosDadosDoDocumento leitura,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, IResolvedorFusoInstitucional fuso, ILogger<OrigemDoCalculoDaClassificacao> logger)
    : IOrigemDoDocumento
{
    Task IOrigemDoDocumento.TravarPedidoAsync(Guid processoId, CancellationToken cancellationToken) =>
        processos.TravarParaCalcularAClassificacaoAsync(processoId, cancellationToken);

    Task<Result<AssinantesDaEmissao>> IOrigemDoDocumento.ReconferirAsync(
        PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken) =>
        conferencia.ReconferirAsync(pedido, instante, cancellationToken);

    async Task<Result<DadosDaOrigem>> IOrigemDoDocumento.LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        OcorrenciaDoItemDoEdital item = Item(documento);
        CalculoDaClassificacao calculo = await leitura
            .LerCalculoAsync(item, ((CalculoDeOrigem)documento.Origem).CalculoId, cancellationToken).ConfigureAwait(false);
        Result<DadosLidosDoDocumento> lidos = await leitura.LerAsync(item, calculo, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<DadosDaOrigem>.Failure(lidos.Error!)
            : ComLocalEData(documento, lidos.Value!);
    }

    // Convive com quem muda inscrição e espera quem calcula: um cálculo novo só é gravado depois de o documento terminar.
    Task IOrigemDoDocumento.TravarFimAsync(Guid processoId, CancellationToken cancellationToken) =>
        processos.TravarParaMudarAInscricaoAsync(processoId, cancellationToken);

    async Task<bool> IOrigemDoDocumento.ContinuaAtualAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(Item(documento), cancellationToken).ConfigureAwait(false);
        return ultimo?.Id == ((CalculoDeOrigem)documento.Origem).CalculoId;
    }

    private Result<DadosDaOrigem> ComLocalEData(DocumentoDoResultado documento, DadosLidosDoDocumento lidos)
    {
        Result<string> localEData = AssinantesNoDocumento.LocalEData(lidos.Resultado.Municipio, documento.PedidoEm, fuso);
        return localEData.IsSuccess
            ? Result<DadosDaOrigem>.Success(new DadosDaClassificacao(lidos, localEData.Value!, documento.Id, logger))
            : Result<DadosDaOrigem>.Failure(localEData.Error!);
    }

    private static OcorrenciaDoItemDoEdital Item(DocumentoDoResultado documento) =>
        OcorrenciaDoItemDoEdital.Criar(documento.ProcessoSeletivoId, documento.ItemDoEdital, documento.CicloDoItem);
}
