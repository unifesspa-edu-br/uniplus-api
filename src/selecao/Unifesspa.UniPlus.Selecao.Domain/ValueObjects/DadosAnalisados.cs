namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados que uma etapa analisa de uma pessoa candidata e de cada membro da família dela, pelo código.</summary>
/// <param name="DoCandidato">Os dados da própria pessoa candidata.</param>
/// <param name="PorOcorrencia">
/// Os dados de cada membro, pelo grupo que se repete e pelo identificador da ocorrência nele: dois grupos podem ter ocorrências com o
/// mesmo identificador, que são pessoas diferentes.
/// </param>
internal sealed record DadosAnalisados(
    IReadOnlySet<string> DoCandidato, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), IReadOnlySet<string>> PorOcorrencia)
{
    internal static DadosAnalisados Nenhum { get; } = new(new HashSet<string>(), new Dictionary<(string, string), IReadOnlySet<string>>());
}
