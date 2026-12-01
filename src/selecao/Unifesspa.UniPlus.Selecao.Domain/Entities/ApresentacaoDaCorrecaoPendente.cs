namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class ApresentacaoDaCorrecaoPendente : EntityBase
{
    public Guid CorrecaoPendenteId { get; private set; }
    public Guid ExigenciaId { get; private set; }
    public string? MembroId { get; private set; }
    public string NomeDoDocumento { get; private set; } = string.Empty;

    private ApresentacaoDaCorrecaoPendente() { }

    public static ApresentacaoDaCorrecaoPendente Criar(Guid correcaoPendenteId, DocumentoExigido exigencia, string? membroId)
    {
        ArgumentNullException.ThrowIfNull(exigencia);
        return new()
        {
            CorrecaoPendenteId = correcaoPendenteId,
            ExigenciaId = exigencia.Id,
            MembroId = membroId,
            NomeDoDocumento = exigencia.TipoDocumentoNome
        };
    }
}
