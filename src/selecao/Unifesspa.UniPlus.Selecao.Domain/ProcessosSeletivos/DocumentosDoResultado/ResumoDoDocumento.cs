namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código SHA-256 dos dados de que o documento do resultado depende: dois pedidos com os mesmos dados têm o mesmo resumo, em qualquer
/// ordem de chegada, e qualquer diferença neles o muda.
/// </summary>
/// <remarks>Os nomes dos campos fazem parte do resumo: trocá-los muda o resumo de documentos já gerados.</remarks>
public static class ResumoDoDocumento
{
    /// <summary>O resumo de tudo o que não depende de quem assina.</summary>
    /// <param name="pareceres">Os pareceres válidos, que quem chama escolhe.</param>
    /// <param name="nomes">Os dados de nome das inscrições do cálculo, como estão gravados.</param>
    public static string SemAssinantes(
        CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> pareceres, FormaDoNomePublico formaDoNome, IReadOnlyCollection<NomeGravado> nomes,
        OrigemDosMotivosDoPreliminar? motivosDoPreliminar = null) =>
        SemAssinantes(calculo, pareceres, formaDoNome, nomes, VersaoDoModeloDoDocumento.DaClassificacao, motivosDoPreliminar);

    internal static string SemAssinantes(
        CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> pareceres, FormaDoNomePublico formaDoNome, IReadOnlyCollection<NomeGravado> nomes,
        int versaoDoModelo, OrigemDosMotivosDoPreliminar? motivosDoPreliminar = null)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(pareceres);
        ArgumentNullException.ThrowIfNull(formaDoNome);
        ArgumentNullException.ThrowIfNull(nomes);
        return Sha256(Conteudo(calculo, pareceres, formaDoNome, nomes, versaoDoModelo, motivosDoPreliminar));
    }

    /// <summary>O resumo do documento inteiro.</summary>
    /// <param name="resumoSemAssinantes">O que <see cref="SemAssinantes"/> devolveu para os mesmos dados.</param>
    /// <param name="aptos">
    /// Quem assina, como o documento guarda. Os dados atuais do cadastro não servem: a transferência de uma pessoa depois do pedido não pode
    /// invalidar o documento.
    /// </param>
    /// <exception cref="ArgumentException">Ninguém assina o documento.</exception>
    public static string ComAssinantes(string resumoSemAssinantes, IReadOnlyList<AssinanteApto> aptos)
    {
        ArgumentException.ThrowIfNullOrEmpty(resumoSemAssinantes);
        ArgumentNullException.ThrowIfNull(aptos);
        if (aptos.Count == 0)
            throw new ArgumentException("O documento do resultado não existe sem quem o assine.", nameof(aptos));
        return Sha256(new JsonObject { ["dados"] = resumoSemAssinantes, ["assinantes"] = Lista(aptos) });
    }

    private static string Sha256(JsonObject conteudo) => HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(conteudo));

    // A versão da configuração entra porque dela saem os nomes de curso, de modalidade e de motivo e as casas da nota.
    private static JsonObject Conteudo(
        CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> pareceres, FormaDoNomePublico formaDoNome, IReadOnlyCollection<NomeGravado> nomes,
        int versaoDoModelo, OrigemDosMotivosDoPreliminar? motivosDoPreliminar) => new()
        {
            ["resultado"] = calculo.ResumoDoResultado,
            ["versaoDaConfiguracao"] = calculo.VersaoConfiguracaoId,
            ["pareceres"] = new JsonArray([.. pareceres.Order().Select(static parecer => JsonValue.Create(parecer))]),
            ["campoDoNome"] = CampoDoNome(formaDoNome),
            ["regraDoNomeAbreviado"] = (formaDoNome as NomeAbreviado)?.Regra,
            ["versaoDoModelo"] = versaoDoModelo,
            ["nomes"] = Lista(nomes),
            ["motivosDoPreliminar"] = motivosDoPreliminar is null ? null : new JsonObject
            {
                ["versaoDaConfiguracao"] = motivosDoPreliminar.VersaoConfiguracaoId,
                ["pareceres"] = new JsonArray([.. motivosDoPreliminar.Pareceres.Order().Select(static id => JsonValue.Create(id))]),
            },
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

    private static JsonArray Lista(IReadOnlyList<AssinanteApto> aptos) => new([.. aptos.Select(static apto => new JsonObject
    {
        ["posicao"] = apto.Posicao,
        ["conta"] = apto.Codigo,
        ["nome"] = apto.Nome,
    })]);
}
