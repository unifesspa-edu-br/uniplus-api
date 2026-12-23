namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As respostas que a etapa analisa num cadastro, e só elas: para avaliar as exigências leem-se também outras, que ficam de fora. O que
/// o sistema calcula não é declaração da pessoa e não entra.
/// </summary>
/// <param name="DoCandidato">As respostas sobre a própria pessoa candidata, pelo código do dado.</param>
/// <param name="PorGrupo">As pessoas de cada grupo que têm alguma resposta analisada, na ordem em que foram informadas.</param>
internal sealed record RespostasAnalisadas(
    IReadOnlyDictionary<string, JsonElement> DoCandidato, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> PorGrupo)
{
    internal static RespostasAnalisadas De(PreenchimentoDoCandidato lido, DadosAnalisados analisados) => Escolher(
        lido.Respostas, lido.Grupos, analisados.DoCandidato.Contains,
        (pessoa, dado) => analisados.PorOcorrencia.TryGetValue(pessoa, out IReadOnlySet<string>? daPessoa) && daPessoa.Contains(dado));

    /// <summary>As mesmas respostas, menos as dos dados informados.</summary>
    internal RespostasAnalisadas Sem(IReadOnlySet<string> dados) =>
        Escolher(DoCandidato, PorGrupo, dado => !dados.Contains(dado), (_, dado) => !dados.Contains(dado));

    private static RespostasAnalisadas Escolher(
        IReadOnlyDictionary<string, JsonElement> doCandidato, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> porGrupo,
        Func<string, bool> incluir, Func<(string Grupo, string OcorrenciaId), string, bool> incluirDaPessoa) => new(
            Respostas(doCandidato, incluir),
            porGrupo.Select(grupo => (Codigo: grupo.Key, Pessoas: Pessoas(grupo.Value, (id, dado) => incluirDaPessoa((grupo.Key, id), dado))))
                .Where(static grupo => grupo.Pessoas.Count > 0)
                .ToDictionary(static grupo => grupo.Codigo, static grupo => grupo.Pessoas, StringComparer.Ordinal));

    private static IReadOnlyList<OcorrenciaDeGrupoInscricao> Pessoas(
        IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas, Func<string, string, bool> incluir) =>
        [.. pessoas.Select(pessoa => new OcorrenciaDeGrupoInscricao(pessoa.Id, Respostas(pessoa.Respostas, dado => incluir(pessoa.Id, dado))))
            .Where(static pessoa => pessoa.Respostas.Count > 0)];

    private static Dictionary<string, JsonElement> Respostas(IReadOnlyDictionary<string, JsonElement> respostas, Func<string, bool> incluir) =>
        respostas.Where(resposta => incluir(resposta.Key)).ToDictionary(StringComparer.Ordinal);
}
