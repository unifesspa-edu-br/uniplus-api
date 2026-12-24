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
    internal static RespostasAnalisadas De(PreenchimentoDoCandidato lido, DadosAnalisados analisados) => new(
        Respostas(lido.Respostas, analisados.DoCandidato.Contains),
        lido.Grupos.Select(grupo => (Codigo: grupo.Key, Pessoas: Pessoas(grupo.Value, (id, dado) =>
                analisados.PorOcorrencia.TryGetValue((grupo.Key, id), out IReadOnlySet<string>? daPessoa) && daPessoa.Contains(dado))))
            .Where(static grupo => grupo.Pessoas.Count > 0)
            .ToDictionary(static grupo => grupo.Codigo, static grupo => grupo.Pessoas, StringComparer.Ordinal));

    private static IReadOnlyList<OcorrenciaDeGrupoInscricao> Pessoas(
        IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas, Func<string, string, bool> incluir) =>
        [.. pessoas.Select(pessoa => new OcorrenciaDeGrupoInscricao(pessoa.Id, Respostas(pessoa.Respostas, dado => incluir(pessoa.Id, dado))))
            .Where(static pessoa => pessoa.Respostas.Count > 0)];

    private static Dictionary<string, JsonElement> Respostas(IReadOnlyDictionary<string, JsonElement> respostas, Func<string, bool> incluir) =>
        respostas.Where(resposta => incluir(resposta.Key)).ToDictionary(StringComparer.Ordinal);
}
