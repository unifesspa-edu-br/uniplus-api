namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que a pessoa enviou numa versão do recurso: as respostas do formulário, os aceites e os documentos. O texto é livre e pode trazer
/// dado de saúde: vai ao banco cifrado, e o texto deste objeto não o mostra.
/// </summary>
public sealed class ConteudoDoRecurso : IEquatable<ConteudoDoRecurso>
{
    private readonly PreenchimentoDoCandidato _preenchimento;

    private ConteudoDoRecurso(PreenchimentoDoCandidato preenchimento, IReadOnlyList<DocumentoNoRecurso> documentos)
    {
        _preenchimento = preenchimento;
        Documentos = documentos;
    }

    public IReadOnlyDictionary<string, JsonElement> Respostas => _preenchimento.Respostas;

    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos => _preenchimento.Grupos;

    public IReadOnlyList<AceiteDeTermo> Aceites => _preenchimento.Aceites;

    public IReadOnlyList<DocumentoNoRecurso> Documentos { get; }

    /// <summary>O que o formulário colheu, ainda sem documento.</summary>
    public static ConteudoDoRecurso Criar(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        IReadOnlyList<AceiteDeTermo> aceites) =>
        new(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, grupos, aceites), []);

    /// <summary>O mesmo conteúdo, com os documentos que a pessoa enviou.</summary>
    public ConteudoDoRecurso ComDocumentos(IReadOnlyList<DocumentoNoRecurso> documentos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        return new(_preenchimento, Array.AsReadOnly([.. documentos]));
    }

    /// <summary>
    /// Os documentos são comparados só pelo arquivo: o SHA-256 chega com a verificação, e quem reenvia o mesmo recurso depois dela não
    /// mudou nada.
    /// </summary>
    public bool Equals(ConteudoDoRecurso? other) =>
        other is not null && _preenchimento.Equals(other._preenchimento) && Arquivos().SetEquals(other.Arquivos());

    public override bool Equals(object? obj) => Equals(obj as ConteudoDoRecurso);

    public override int GetHashCode() => HashCode.Combine(_preenchimento, Arquivos().Count);

    public override string ToString() => nameof(ConteudoDoRecurso);

    private HashSet<Guid> Arquivos() => [.. Documentos.Select(static documento => documento.ArquivoId)];
}
