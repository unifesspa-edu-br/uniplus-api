namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Decifra os nomes e pede à origem os arquivos do documento do resultado. Não usa o banco: pode acontecer fora de transação e sem trava.
/// </summary>
public sealed class MontagemDosArquivosDoDocumento(INomesDasInscricoes nomes)
{
    internal async Task<IReadOnlyList<ArquivoAConverter>> MontarAsync(
        DocumentoDoResultado documento, DadosDaOrigem dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(dados);
        IReadOnlyDictionary<Guid, string> decifrados = await nomes.DecifrarAsync(dados.Nomes, cancellationToken).ConfigureAwait(false);
        return dados.Montar(decifrados, documento.AssinantesGravados());
    }
}
