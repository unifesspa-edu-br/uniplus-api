namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Como o formulário titula cada ocorrência de um grupo repetível: a do próprio candidato é <c>Você (candidato)</c> e as demais
/// são integrantes, numerados a partir de 1 na ordem da lista. No comprovante, o nome informado do familiar substitui o número.
/// </summary>
internal static class TitulosDasOcorrencias
{
    public const string DoCandidato = "Você (candidato)";

    private const string NomeDoFamiliar = "NOME_MEMBRO_FAMILIA";

    /// <summary>
    /// O título de cada ocorrência respondida: o nome informado do familiar ou, sem ele, o número. O id da ocorrência só é único dentro do
    /// grupo, e por isso o título se acha pelos dois.
    /// </summary>
    public static Dictionary<(string Grupo, string OcorrenciaId), string> Dos(IReadOnlyList<GrupoDoProcesso> grupos, ComprovanteLido lido) =>
        Dos(grupos, lido.Grupos, lido.FormaDosIdentificadores);

    public static Dictionary<(string Grupo, string OcorrenciaId), string> Dos(
        IReadOnlyList<GrupoDoProcesso> grupos, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> respondidos,
        FormaDoIdentificador forma, string tituloDoCandidato = DoCandidato)
    {
        Dictionary<(string Grupo, string OcorrenciaId), string> titulos = [];
        foreach (GrupoDoProcesso grupo in grupos.Where(g => respondidos.ContainsKey(g.Codigo)))
        {
            foreach ((string id, string titulo) in ComONome(
                grupo, [.. Do(grupo.IncluiCandidato, respondidos[grupo.Codigo], tituloDoCandidato)], forma))
            {
                titulos.TryAdd((grupo.Codigo, id), titulo);
            }
        }

        return titulos;
    }

    /// <summary>O título de cada ocorrência de um grupo, na ordem da lista.</summary>
    /// <param name="incluiCandidato">Se o próprio candidato é um dos membros do grupo.</param>
    /// <param name="ocorrencias">As ocorrências respondidas do grupo.</param>
    /// <param name="tituloDoCandidato">Como a ocorrência dele é chamada por quem lê.</param>
    internal static IEnumerable<(OcorrenciaDeGrupoInscricao Ocorrencia, string Titulo)> Do(
        bool incluiCandidato, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias, string tituloDoCandidato)
    {
        OcorrenciaDeGrupoInscricao? doCandidato = incluiCandidato
            ? ocorrencias.FirstOrDefault(static o => CandidatoComoMembro.EhDoCandidato(o.Respostas))
            : null;
        int integrante = 0;
        foreach (OcorrenciaDeGrupoInscricao ocorrencia in ocorrencias)
        {
            yield return (ocorrencia, ocorrencia == doCandidato ? tituloDoCandidato : $"Integrante {++integrante}");
        }
    }

    // Familiares do grupo com o mesmo nome se distinguem pelo número de cada um.
    private static IEnumerable<(string Id, string Titulo)> ComONome(
        GrupoDoProcesso grupo, IReadOnlyList<(OcorrenciaDeGrupoInscricao Ocorrencia, string Titulo)> pessoas, FormaDoIdentificador forma)
    {
        OcorrenciaDeGrupoInscricao? candidato = grupo.IncluiCandidato
            ? pessoas.Select(static pessoa => pessoa.Ocorrencia).FirstOrDefault(static pessoa => CandidatoComoMembro.EhDoCandidato(pessoa.Respostas))
            : null;
        string?[] nomes = [.. pessoas.Select(p => p.Ocorrencia == candidato ? null : NomeInformado(grupo, p.Ocorrencia, forma))];
        ILookup<string, string> iguais = nomes.OfType<string>().ToLookup(static nome => nome, StringComparer.OrdinalIgnoreCase);
        return pessoas.Zip(nomes, (pessoa, nome) => (pessoa.Ocorrencia.Id, Titulo(pessoa.Titulo, nome)));

        string Titulo(string numerado, string? nome) => nome is null ? numerado : iguais[nome].Count() > 1 ? $"{nome} ({numerado})" : nome;
    }

    // O nome identificador só vira título para quem o lê completo nas respostas.
    private static string? NomeInformado(GrupoDoProcesso grupo, OcorrenciaDeGrupoInscricao familiar, FormaDoIdentificador forma) =>
        grupo.Subitens.TryGetValue(NomeDoFamiliar, out DadoDoProcesso? campo)
        && (!campo.EhIdentificador || forma == FormaDoIdentificador.Completo)
        && familiar.Respostas.TryGetValue(NomeDoFamiliar, out JsonElement nome) && nome.ValueKind == JsonValueKind.String
            ? FormaDoItem.TextoOpcional(nome.GetString())
            : null;
}
