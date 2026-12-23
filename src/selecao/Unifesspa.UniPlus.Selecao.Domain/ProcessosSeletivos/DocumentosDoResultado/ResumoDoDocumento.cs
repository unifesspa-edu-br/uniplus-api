namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código SHA-256 dos dados de que o documento do resultado depende: dois pedidos com os mesmos dados têm o mesmo resumo, em qualquer
/// ordem de chegada, e qualquer diferença neles o muda.
/// </summary>
/// <remarks>Os nomes dos campos fazem parte do resumo: trocá-los muda o resumo de documentos já gerados.</remarks>
public static class ResumoDoDocumento
{
    /// <param name="pareceres">Os pareceres válidos, que quem chama escolhe.</param>
    /// <param name="nomes">Os dados de nome das inscrições do cálculo, como estão gravados.</param>
    public static string De(
        CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> pareceres, FormaDoNomePublico formaDoNome, IReadOnlyCollection<NomeGravado> nomes)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(pareceres);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        ArgumentNullException.ThrowIfNull(nomes);
        return HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(Conteudo(calculo, pareceres, formaDoNome, nomes)));
    }

    // A versão da configuração entra porque dela saem os nomes de curso, de modalidade e de motivo e as casas da nota.
    private static JsonObject Conteudo(
        CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> pareceres, FormaDoNomePublico formaDoNome, IReadOnlyCollection<NomeGravado> nomes) => new()
        {
            ["resultado"] = calculo.ResumoDoResultado,
            ["versaoDaConfiguracao"] = calculo.VersaoConfiguracaoId,
            ["pareceres"] = new JsonArray([.. pareceres.Order().Select(static parecer => JsonValue.Create(parecer))]),
            ["campoDoNome"] = CampoDoNome(formaDoNome),
            ["regraDoNomeAbreviado"] = (formaDoNome as NomeAbreviado)?.Regra,
            ["versaoDoModelo"] = VersaoDoModeloDoDocumento.Atual,
            ["nomes"] = Lista(nomes),
        };

    private static string? CampoDoNome(FormaDoNomePublico formaDoNome) => formaDoNome switch
    {
        NomeCompleto => ConfiguracaoDivulgacao.Nome,
        NomeAbreviado => ConfiguracaoDivulgacao.NomeAbreviado,
        _ => null,
    };

    private static JsonArray Lista(IReadOnlyCollection<NomeGravado> nomes) => new([.. nomes
        .OrderBy(static nome => nome.InscricaoId)
        .ThenBy(static nome => nome.DadoCodigo, StringComparer.Ordinal)
        .ThenBy(static nome => nome.Valor, StringComparer.Ordinal)
        .Select(static nome => new JsonObject
        {
            ["inscricao"] = nome.InscricaoId,
            ["dado"] = nome.DadoCodigo,
            ["valor"] = nome.Valor,
        })]);
}
