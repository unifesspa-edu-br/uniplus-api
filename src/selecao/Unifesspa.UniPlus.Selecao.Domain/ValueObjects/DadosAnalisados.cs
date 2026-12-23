namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados que uma etapa analisa de uma pessoa candidata e de cada membro da família dela, pelo código.</summary>
/// <param name="DoCandidato">Os dados da própria pessoa candidata.</param>
/// <param name="PorOcorrencia">Os dados de cada membro, pelo identificador da ocorrência no grupo que se repete.</param>
internal sealed record DadosAnalisados(IReadOnlySet<string> DoCandidato, IReadOnlyDictionary<string, IReadOnlySet<string>> PorOcorrencia)
{
    internal static DadosAnalisados Nenhum { get; } = new(new HashSet<string>(), new Dictionary<string, IReadOnlySet<string>>());

    /// <summary>Se o dado é analisado: na ocorrência informada ou, sem ela, na própria pessoa candidata.</summary>
    internal bool Inclui(string dado, string? ocorrencia) => ocorrencia is null
        ? DoCandidato.Contains(dado)
        : PorOcorrencia.TryGetValue(ocorrencia, out IReadOnlySet<string>? doMembro) && doMembro.Contains(dado);
}
