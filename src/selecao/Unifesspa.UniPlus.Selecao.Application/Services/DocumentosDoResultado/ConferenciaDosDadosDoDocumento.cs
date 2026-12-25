namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Lê os dados de um documento do resultado na origem dele e confere se ainda são os do pedido.</summary>
/// <remarks>As duas operações lançam <see cref="InvalidOperationException"/> quando a origem não consegue ler os dados.</remarks>
public sealed class ConferenciaDosDadosDoDocumento(ILeituraNoMesmoInstante mesmoInstante, OrigensDoDocumento origens)
{
    /// <summary>Lê num mesmo instante do banco, sem trava. Exige que não haja transação aberta.</summary>
    /// <returns>Os dados, ou nulo quando mudaram depois do pedido.</returns>
    internal Task<DadosDaOrigem?> LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken) =>
        mesmoInstante.LerAsync(token => LerSeNaoMudaramAsync(origens.Da(documento.Origem), documento, token), cancellationToken);

    /// <summary>Verdadeiro se a origem continua atual e nenhum dado do documento mudou. Quem chama travou a origem ou lê no mesmo instante.</summary>
    internal async Task<bool> ContinuamOsMesmosAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        IOrigemDoDocumento origem = origens.Da(documento.Origem);
        return await origem.ContinuaAtualAsync(documento, cancellationToken).ConfigureAwait(false)
            && await LerSeNaoMudaramAsync(origem, documento, cancellationToken).ConfigureAwait(false) is not null;
    }

    private static async Task<DadosDaOrigem?> LerSeNaoMudaramAsync(
        IOrigemDoDocumento origem, DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        Result<DadosDaOrigem> lidos = await origem.LerAsync(documento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure)
            throw new InvalidOperationException($"Os dados do documento não puderam ser lidos: {lidos.Error!.Code}.");
        string resumo = ResumoDoDocumento.ComAssinantes(lidos.Value!.ResumoSemAssinantes, documento.AssinantesAptos());
        return resumo == documento.ResumoDosDados ? lidos.Value : null;
    }
}
