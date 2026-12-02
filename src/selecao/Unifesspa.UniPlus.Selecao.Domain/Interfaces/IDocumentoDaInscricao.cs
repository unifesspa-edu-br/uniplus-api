namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public interface IDocumentoDaInscricao
{
    Guid Id { get; }
    Guid ExigenciaId { get; }
    string? MembroId { get; }
    string NomeDoDocumento { get; }
}
