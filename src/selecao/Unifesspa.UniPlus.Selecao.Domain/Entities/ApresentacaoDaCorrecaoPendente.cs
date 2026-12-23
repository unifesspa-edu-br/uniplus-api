namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ApresentacaoDaCorrecaoPendente : EntityBase, IDocumentoDaInscricao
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

    /// <summary>O documento já enviado na correção pendente, para o arquivo dele que só vale no envio seguinte.</summary>
    public static ApresentacaoDaCorrecaoPendente CriarDoDocumento(Guid correcaoPendenteId, ApresentacaoDeDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return new()
        {
            CorrecaoPendenteId = correcaoPendenteId,
            ExigenciaId = documento.ExigenciaId,
            MembroId = documento.MembroId,
            NomeDoDocumento = documento.NomeDoDocumento
        };
    }
}
