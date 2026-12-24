namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Os arquivos que quem avalia teve diante de si ao decidir um documento.</summary>
/// <param name="ItemId">O documento (<see cref="ItemDaAnalise.ItemId"/>).</param>
/// <param name="ComprovanteId">O comprovante do envio analisado.</param>
/// <param name="Sha256DosArquivos">O SHA-256 de cada arquivo; vazio no documento que não foi apresentado.</param>
public sealed record ArquivosDoItem(Guid ItemId, Guid ComprovanteId, IReadOnlyCollection<string> Sha256DosArquivos)
{
    public override string ToString() => nameof(ArquivosDoItem);
}
