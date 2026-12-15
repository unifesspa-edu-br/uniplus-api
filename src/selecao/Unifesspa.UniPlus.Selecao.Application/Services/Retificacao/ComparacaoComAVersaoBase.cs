namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using Abstractions;

using DocumentoDaConfiguracao;

using Domain.Entities;
using Domain.ProcessosSeletivos.Retificacao;

using ExportacaoDaVersaoPublicada;

using Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Compara o documento enviado com a versão base projetada e normalizada como na exportação, sem contar campos de leitura.
/// As partes são casadas pela chave; as reincluídas também são comparadas com a última versão em que constaram.
/// O resultado identifica o bloco, a parte, o campo e o ponteiro de cada diferença.
/// </summary>
public sealed class ComparacaoComAVersaoBase(
    IProjecaoDaVersaoPublicada projecao, IEsquemaDoDocumentoDaConfiguracao esquema)
{
    internal AlteracoesDoDocumento Comparar(VersaoConfiguracao versaoBase, JsonObject enviado)
    {
        JsonObject daBase = ProjetarParaComparacao(versaoBase);
        JsonObject copia = EnviadoParaComparacao(enviado);
        return DiferencasDoDocumento.Entre(daBase, copia, esquema.Forma, PartesJaPublicadas.Nenhuma);
    }

    internal AlteracoesDoDocumento CompararComAsJaPublicadas(VersaoConfiguracao versaoBase, JsonObject enviado,
        IReadOnlyDictionary<string, ExigenciaJaPublicada> publicadas, AlteracoesDoDocumento alteracoes)
    {
        JsonObject daBase = ProjetarParaComparacao(versaoBase);
        JsonObject copia = EnviadoParaComparacao(enviado);
        PartesJaPublicadas partes = PrepararPartes(alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida), publicadas);
        return DiferencasDoDocumento.Entre(daBase, copia, esquema.Forma, partes);
    }

    private PartesJaPublicadas PrepararPartes(IEnumerable<string> incluidas, IReadOnlyDictionary<string, ExigenciaJaPublicada> lidas)
    {
        Dictionary<string, ExigenciaJaPublicada> necessarias = incluidas.Where(lidas.ContainsKey).ToDictionary(chave => chave, chave => lidas[chave], StringComparer.Ordinal);
        Dictionary<VersaoConfiguracao, JsonObject> versoes = necessarias.Values.Select(static item => item.UltimaVersao).Distinct().ToDictionary(versao => versao, ProjetarParaComparacao);
        Dictionary<string, JsonNode?> partes = new(StringComparer.Ordinal);
        foreach ((string chave, ExigenciaJaPublicada identidade) in necessarias)
        {
            JsonArray? lista = ExigenciasDoDocumento.Lista(versoes[identidade.UltimaVersao]);
            partes[chave] = lista?.FirstOrDefault(item => item?["chave"]?.GetValue<string>() == chave);
        }
        return new(new Dictionary<string, IReadOnlyDictionary<string, JsonNode?>>(StringComparer.Ordinal) { [AlteracoesDoDocumento.PonteiroDasExigencias] = partes });
    }

    private JsonObject EnviadoParaComparacao(JsonObject enviado)
    {
        JsonObject copia = (JsonObject)enviado.DeepClone();
        new NormalizacaoDoDocumento(esquema.Forma).ParaComparar(copia);
        return copia;
    }

    private JsonObject ProjetarParaComparacao(VersaoConfiguracao versao)
    {
        JsonObject documento = Projetar(versao);
        new NormalizacaoDoDocumento(esquema.Forma).ParaComparar(documento);
        return documento;
    }

    internal JsonObject Projetar(VersaoConfiguracao versao)
    {
        Result<JsonObject> resultado = projecao.Projetar(new VersaoPublicada(versao.ProcessoSeletivoId, versao.NumeroVersao, versao.VigenteAPartirDe, versao.ConfiguracaoCongelada));
        JsonObject documento = resultado.Value ?? throw new InvalidOperationException(resultado.Error?.Message);
        new NormalizacaoDoDocumento(esquema.Forma).Normalizar(documento);
        return documento;
    }
}
