namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// Um dado que o documento enviou e a leitura não adotou, com o código do grupo repetível de que ele é campo. O grupo é nulo quando o dado
/// é item de formulário ou cálculo, e vazio quando o grupo foi enviado sem código. A marca da inscrição só é falsa quando o documento diz
/// que o formulário não é respondido nela.
/// </summary>
internal sealed record DadoEnviadoSemAdocao(string Codigo, string? Grupo, bool PodeSerDaInscricao);

/// <summary>
/// Os códigos dos grupos, dos formulários e dos dados que o documento enviou e a leitura não adotou. O dado enviado como item num lugar e
/// como campo de grupo noutro vale como item, tanto entre todos os enviados quanto entre os que podem ser da inscrição.
/// </summary>
internal sealed record PartesEnviadasSemAdocao(
    IReadOnlySet<string> Grupos, IReadOnlySet<string> Formularios, IReadOnlyList<DadoEnviadoSemAdocao> Enviados)
{
    internal IReadOnlyDictionary<string, DadoEnviadoSemAdocao> Dados { get; } = PorCodigo(Enviados);

    internal IReadOnlyDictionary<string, DadoEnviadoSemAdocao> DadosQuePodemSerDaInscricao { get; } = PorCodigo(Enviados.Where(static dado => dado.PodeSerDaInscricao));

    internal static PartesEnviadasSemAdocao Nenhuma { get; } = Das([], [], []);

    internal static PartesEnviadasSemAdocao Das(IEnumerable<string> grupos, IEnumerable<string> formularios, IEnumerable<DadoEnviadoSemAdocao> dados) =>
        new(Conjunto(grupos), Conjunto(formularios), [.. dados]);

    internal static PartesEnviadasSemAdocao Reunir(IEnumerable<PartesEnviadasSemAdocao> partes)
    {
        PartesEnviadasSemAdocao[] reunidas = [.. partes];
        return Das(
            reunidas.SelectMany(static parte => parte.Grupos),
            reunidas.SelectMany(static parte => parte.Formularios),
            reunidas.SelectMany(static parte => parte.Enviados));
    }

    private static HashSet<string> Conjunto(IEnumerable<string> codigos) => new(codigos, StringComparer.Ordinal);

    private static Dictionary<string, DadoEnviadoSemAdocao> PorCodigo(IEnumerable<DadoEnviadoSemAdocao> dados) =>
        dados.GroupBy(static dado => dado.Codigo, StringComparer.Ordinal)
            .ToDictionary(static mesmos => mesmos.Key, static mesmos => mesmos.FirstOrDefault(static dado => dado.Grupo is null) ?? mesmos.First(), StringComparer.Ordinal);
}
