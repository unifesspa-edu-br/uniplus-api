namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que a pessoa escreveu numa versão do recurso: as respostas do formulário e os aceites. É texto livre, que pode trazer dado de
/// saúde: vai ao banco cifrado, e o texto deste objeto não o mostra.
/// </summary>
public sealed class ConteudoDoRecurso : IEquatable<ConteudoDoRecurso>
{
    private readonly PreenchimentoDoCandidato _preenchimento;

    private ConteudoDoRecurso(PreenchimentoDoCandidato preenchimento) => _preenchimento = preenchimento;

    public IReadOnlyDictionary<string, JsonElement> Respostas => _preenchimento.Respostas;

    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos => _preenchimento.Grupos;

    public IReadOnlyList<AceiteDeTermo> Aceites => _preenchimento.Aceites;

    public static ConteudoDoRecurso Criar(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        IReadOnlyList<AceiteDeTermo> aceites) =>
        new(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, grupos, aceites));

    public bool Equals(ConteudoDoRecurso? other) => other is not null && _preenchimento.Equals(other._preenchimento);

    public override bool Equals(object? obj) => Equals(obj as ConteudoDoRecurso);

    public override int GetHashCode() => _preenchimento.GetHashCode();

    public override string ToString() => nameof(ConteudoDoRecurso);
}
