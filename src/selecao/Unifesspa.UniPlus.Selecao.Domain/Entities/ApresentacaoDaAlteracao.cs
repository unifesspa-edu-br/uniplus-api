namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class ApresentacaoDaAlteracao : EntityBase
{
    public Guid AlteracaoId { get; private set; }
    public Guid ExigenciaId { get; private set; }
    public string? MembroId { get; private set; }
    public string NomeDoDocumento { get; private set; } = string.Empty;

    private ApresentacaoDaAlteracao() { }

    public static ApresentacaoDaAlteracao Criar(Guid alteracaoId, DocumentoExigido exigencia, string? membroId)
    {
        ArgumentNullException.ThrowIfNull(exigencia);
        return new()
        {
            AlteracaoId = alteracaoId,
            ExigenciaId = exigencia.Id,
            MembroId = membroId,
            NomeDoDocumento = exigencia.TipoDocumentoNome
        };
    }
}
