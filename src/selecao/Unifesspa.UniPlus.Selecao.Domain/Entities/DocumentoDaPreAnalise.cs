namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um documento que quem concluiu a pré-análise podia abrir: de qual comprovante veio e, cifrados, a quantidade e o SHA-256 do
/// conjunto de arquivos. O comprovante não muda, mas o que vale para a inscrição muda, e sem este registro não se sabe depois o que
/// foi lido.
/// </summary>
public sealed class DocumentoDaPreAnalise : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid ConclusaoId { get; private init; }
    public Guid ExigenciaId { get; private init; }
    public string? OcorrenciaId { get; private init; }
    public Guid ComprovanteId { get; private init; }
    public ConteudoCifradoDoParecer Conteudo { get; private init; } = null!;

    private DocumentoDaPreAnalise() { }

    public static DocumentoDaPreAnalise Do(Guid conclusaoId, DocumentoCifradoDaPreAnalise cifrado)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.Id, Guid.Empty, nameof(cifrado));
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.ExigenciaId, Guid.Empty, nameof(cifrado));
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.ComprovanteId, Guid.Empty, nameof(cifrado));
        return new()
        {
            Id = cifrado.Id,
            ConclusaoId = conclusaoId,
            ExigenciaId = cifrado.ExigenciaId,
            OcorrenciaId = cifrado.OcorrenciaId,
            ComprovanteId = cifrado.ComprovanteId,
            Conteudo = cifrado.Conteudo,
        };
    }
}
