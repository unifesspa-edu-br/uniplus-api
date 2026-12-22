namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using Abstractions;

using DocumentoDaConfiguracao;

using Domain.Entities;
using Domain.ProcessosSeletivos.Retificacao;

using ExportacaoDaVersaoPublicada;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Compara o documento enviado com a versão base projetada e normalizada como na exportação, sem contar campos de leitura,
/// valores padrão omitidos nem requisitos que a exigência mantida herdou do tipo de documento.
/// As partes são casadas pela chave; as reincluídas também são comparadas com a última versão em que constaram.
/// O resultado identifica o bloco, a parte, o campo e o ponteiro de cada diferença.
/// </summary>
public sealed class ComparacaoComAVersaoBase(
    IProjecaoDaVersaoPublicada projecao, IEsquemaDoDocumentoDaConfiguracao esquema)
{
    internal AlteracoesDoDocumento Comparar(VersaoConfiguracao versaoBase, JsonObject enviado)
    {
        (JsonObject daBase, JsonObject copia) = ParaComparacao(versaoBase, enviado);
        return DiferencasDoDocumento.Entre(daBase, copia, esquema.Forma, PartesJaPublicadas.Nenhuma);
    }

    internal AlteracoesDoDocumento CompararComAsJaPublicadas(VersaoConfiguracao versaoBase, JsonObject enviado,
        PartesJaPublicadasLidas publicadas, AlteracoesDoDocumento alteracoes)
    {
        (JsonObject daBase, JsonObject copia) = ParaComparacao(versaoBase, enviado);
        PartesJaPublicadas partes = PrepararPartes(alteracoes, publicadas);
        return DiferencasDoDocumento.Entre(daBase, copia, esquema.Forma, partes);
    }

    private PartesJaPublicadas PrepararPartes(AlteracoesDoDocumento alteracoes, PartesJaPublicadasLidas lidas)
    {
        Dictionary<string, VersaoConfiguracao> exigencias = alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida)
            .Where(lidas.Exigencias.ContainsKey).ToDictionary(chave => chave, chave => lidas.Exigencias[chave].UltimaVersao, StringComparer.Ordinal);
        Dictionary<string, VersaoConfiguracao> formularios = alteracoes.ChavesDosFormulariosIncluidos()
            .Where(lidas.UltimaVersaoDosFormularios.ContainsKey).ToDictionary(chave => chave, chave => lidas.UltimaVersaoDosFormularios[chave], StringComparer.Ordinal);
        Dictionary<VersaoConfiguracao, JsonObject> versoes = exigencias.Values.Concat(formularios.Values).Distinct().ToDictionary(versao => versao, ProjetarParaComparacao);
        return new(new Dictionary<string, IReadOnlyDictionary<string, JsonNode?>>(StringComparer.Ordinal)
        {
            [AlteracoesDoDocumento.PonteiroDasExigencias] = Partes(exigencias, versoes, AlteracoesDoDocumento.PonteiroDasExigencias, "chave"),
            [AlteracoesDoDocumento.PonteiroDosFormularios] = Partes(formularios, versoes, AlteracoesDoDocumento.PonteiroDosFormularios, "codigo"),
        });
    }

    // A herança se completa antes da normalização: depois dela, o requisito escrito com o valor padrão não se distingue do omitido.
    private (JsonObject DaBase, JsonObject Enviado) ParaComparacao(VersaoConfiguracao versaoBase, JsonObject enviado)
    {
        JsonObject daBase = Projetar(versaoBase);
        JsonObject copia = (JsonObject)enviado.DeepClone();
        RequisitosHerdadosDaExigencia.Completar(copia, daBase);
        NormalizacaoDoDocumento normalizacao = new(esquema.Forma);
        normalizacao.ParaComparar(daBase);
        normalizacao.ParaComparar(copia);
        return (daBase, copia);
    }

    private JsonObject ProjetarParaComparacao(VersaoConfiguracao versao)
    {
        JsonObject documento = Projetar(versao);
        new NormalizacaoDoDocumento(esquema.Forma).ParaComparar(documento);
        return documento;
    }

    private static Dictionary<string, JsonNode?> Partes(Dictionary<string, VersaoConfiguracao> necessarias,
        Dictionary<VersaoConfiguracao, JsonObject> versoes, string ponteiro, string identidade) =>
        necessarias.ToDictionary(static item => item.Key,
            item => (PonteiroJson.Resolver(versoes[item.Value], ponteiro) as JsonArray)?.FirstOrDefault(no => no?[identidade]?.GetValue<string>() == item.Key), StringComparer.Ordinal);

    internal JsonObject Projetar(VersaoConfiguracao versao)
    {
        Result<JsonObject> resultado = projecao.Projetar(new VersaoPublicada(versao.ProcessoSeletivoId, versao.NumeroVersao, versao.VigenteAPartirDe, versao.ConfiguracaoCongelada));
        JsonObject documento = resultado.Value ?? throw new InvalidOperationException(resultado.Error?.Message);
        new NormalizacaoDoDocumento(esquema.Forma).Normalizar(documento);
        return documento;
    }
}
