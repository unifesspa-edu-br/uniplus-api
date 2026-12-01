namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Leitura dos documentos exigidos: exigências, modelo, idade máxima de emissão e obrigatoriedades.
/// </summary>
internal static class LeituraDosDocumentosExigidos
{
    /// <summary>
    /// Orquestra o bloco inteiro: <c>exigencias</c>, <c>obrigatoriedades</c> (e o predicado que as condiciona),
    /// <c>referenciaTemporalDados</c> e <c>metadadosDados</c>. O bloco de topo <c>regrasDeComprovacao</c> é irmão
    /// deste, e por isso não é lido aqui.
    /// </summary>
    internal static (
        ResultadoConformidade? Conformidade,
        IReadOnlyList<DocumentoExigido> DocumentosExigidos,
        ReferenciaTemporalDados? ReferenciaTemporalDados,
        IReadOnlyDictionary<string, MetadadoDadoCongelado>? MetadadosDadosCongelados)
        LerDocumentosExigidos(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject bloco = leitor.Objeto(payload, "documentosExigidos", "$");
        if (leitor.Falhou)
        {
            return (null, [], null, null);
        }

        return LerBlocoDosDocumentos(leitor, bloco);
    }

    private static (
        ResultadoConformidade? Conformidade,
        IReadOnlyList<DocumentoExigido> DocumentosExigidos,
        ReferenciaTemporalDados? ReferenciaTemporalDados,
        IReadOnlyDictionary<string, MetadadoDadoCongelado>? MetadadosDadosCongelados)
        LerBlocoDosDocumentos(LeitorEnvelope leitor, JsonObject bloco)
    {
        leitor.ExigirChaves(
            bloco, "documentosExigidos",
            "exigencias", "obrigatoriedades", "referenciaTemporalDosDados", "datasDeReferenciaDosDados", "donosDosDadosCalculados", "definicoesDosDados");

        IReadOnlyList<DocumentoExigido> exigencias = LeituraDasExigencias.LerExigencias(leitor, bloco);
        ResultadoConformidade? conformidade = LerObrigatoriedades(leitor, bloco);
        ReferenciaTemporalDados? referenciaTemporalDados = LeituraDosDados.LerReferenciaTemporalDadosPolitica(leitor, bloco);

        IReadOnlyDictionary<string, MetadadoDadoCongelado> metadadosDados = LerDadosDeReferencia(leitor, bloco);

        return leitor.Falhou
            ? (null, [], null, null)
            : (conformidade, exigencias, referenciaTemporalDados, metadadosDados);
    }

    private static Dictionary<string, MetadadoDadoCongelado> LerDadosDeReferencia(LeitorEnvelope leitor, JsonObject bloco)
    {
        // A data resolvida participa do payload fechado; a prova de coerência é o round-trip.
        leitor.Array(bloco, "datasDeReferenciaDosDados", "documentosExigidos");
        return LeituraDosMetadadosDosDados.LerMetadadosDados(leitor, bloco);
    }

    /// <summary>Reaproveita <see cref="LerPredicadoObrigatoriedade"/> para o predicado de cada regra.</summary>
    internal static ResultadoConformidade? LerObrigatoriedades(LeitorEnvelope leitor, JsonObject bloco)
    {
        JsonArray array = leitor.Array(bloco, "obrigatoriedades", "documentosExigidos");
        if (leitor.Falhou)
        {
            return null;
        }

        List<RegraAvaliada>? regras = LeituraDeItens.Ler(leitor, array, "documentosExigidos.obrigatoriedades", LerRegraAvaliada);
        return regras is null || regras.Count == 0 ? null : new ResultadoConformidade(regras, []);
    }

    private static PredicadoObrigatoriedade? LerPredicadoDaRegra(LeitorEnvelope leitor, JsonObject item, string path)
    {
        JsonObject predicadoJson = leitor.Objeto(item, "condicoes", path);
        return leitor.Falhou ? null : LerPredicadoObrigatoriedade(leitor, predicadoJson, $"{path}.condicoes");
    }

    private static RegraAvaliada? LerRegraAvaliada(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(
            item, path,
            "regraId", "regraCodigo", "categoria", "tipoProcessoCodigoAvaliado", "condicoes",
            "aprovada", "baseLegal", "atoNormativoUrl", "portariaInterna", "descricaoHumana",
            "vigenciaInicio", "vigenciaFim", "hash");

        IdentificacaoDaRegra identificacao = LerIdentificacaoDaRegra(leitor, item, path);
        if (leitor.Falhou)
        {
            return null;
        }

        return MontarRegraAvaliada(leitor, item, path, identificacao);
    }

    private static IdentificacaoDaRegra LerIdentificacaoDaRegra(LeitorEnvelope leitor, JsonObject item, string path) => new(
        leitor.Identificador(item, "regraId", path),
        leitor.TextoNaoVazio(item, "regraCodigo", path),
        leitor.CodigoDeContrato<CategoriaObrigatoriedade>(item, "categoria", path),
        leitor.TextoNaoVazio(item, "tipoProcessoCodigoAvaliado", path),
        LerPredicadoDaRegra(leitor, item, path));

    private static RegraAvaliada? MontarRegraAvaliada(LeitorEnvelope leitor, JsonObject item, string path, IdentificacaoDaRegra identificacao)
    {
        bool aprovada = leitor.Booleano(item, "aprovada", path);
        string baseLegal = leitor.TextoNaoVazio(item, "baseLegal", path);
        string? atoNormativoUrl = leitor.TextoOpcional(item, "atoNormativoUrl", path);
        string? portariaInterna = leitor.TextoOpcional(item, "portariaInterna", path);
        string descricaoHumana = leitor.TextoNaoVazio(item, "descricaoHumana", path);
        DateOnly vigenciaInicio = leitor.Data(item, "vigenciaInicio", path);
        DateOnly? vigenciaFim = leitor.DataOpcional(item, "vigenciaFim", path);
        string hash = leitor.TextoNaoVazio(item, "hash", path);
        return leitor.Falhou ? null : new RegraAvaliada(
            identificacao.Id, identificacao.Codigo, identificacao.Categoria, identificacao.TipoProcesso, identificacao.Predicado!,
            aprovada, null, baseLegal, atoNormativoUrl, portariaInterna, descricaoHumana, vigenciaInicio, vigenciaFim, hash);
    }

    private sealed record IdentificacaoDaRegra(
        Guid Id, string Codigo, CategoriaObrigatoriedade Categoria, string TipoProcesso, PredicadoObrigatoriedade? Predicado);

    /// <summary>
    /// A variante vem do campo <c>tipo</c> (o próprio envelope carrega o discriminador
    /// aqui — ao contrário de <see cref="LeituraDoDesempate.LerParametrosDesempate"/>, não há um "código de regra"
    /// externo aos parâmetros para decidir a forma; <c>PredicadoObrigatoriedade</c> já é a
    /// discriminated union completa que o domínio serializa).
    /// </summary>
    internal static PredicadoObrigatoriedade? LerPredicadoObrigatoriedade(LeitorEnvelope leitor, JsonObject predicado, string path)
    {
        leitor.ExigirChaves(predicado, path, "tipo", "parametros");
        string tipo = leitor.TextoNaoVazio(predicado, "tipo", path);
        JsonObject parametros = leitor.Objeto(predicado, "parametros", path);
        if (leitor.Falhou)
        {
            return null;
        }

        return LerVarianteDoPredicado(leitor, tipo, parametros, path);
    }

    private static PredicadoObrigatoriedade? LerVarianteDoPredicado(LeitorEnvelope leitor, string tipo, JsonObject parametros, string path)
    {
        string parametrosPath = $"{path}.parametros";
        return tipo switch
        {
            "etapaObrigatoria" => LerParametroUnico(leitor, parametros, parametrosPath, "tipoEtapaCodigo", static codigo => new EtapaObrigatoria(codigo)),
            "desempateDeveIncluir" => LerParametroUnico(leitor, parametros, parametrosPath, "criterio", static criterio => new DesempateDeveIncluir(criterio)),
            "modalidadesMinimas" => LerListaDeParametro(leitor, parametros, parametrosPath, "codigos", static codigos => new ModalidadesMinimas(codigos)),
            "atendimentoDisponivel" => LerListaDeParametro(leitor, parametros, parametrosPath, "necessidades", static necessidades => new AtendimentoDisponivel(necessidades)),
            "documentoObrigatorioParaModalidade" => LerDocumentoObrigatorioParaModalidade(leitor, parametros, parametrosPath),
            "concorrenciaDuplaObrigatoria" => LerSemParametros(leitor, parametros, parametrosPath),
            "customizado" => LerCustomizado(leitor, parametros, parametrosPath),
            _ => leitor.Propagar<PredicadoObrigatoriedade>(new DomainError(
                ErrosCodecEnvelope.RegraDesconhecida,
                $"O tipo de condição de obrigatoriedade não é reconhecido em '{path}'.")),
        };
    }

    private static PredicadoObrigatoriedade? LerParametroUnico(
        LeitorEnvelope leitor,
        JsonObject parametros,
        string parametrosPath,
        string chave,
        Func<string, PredicadoObrigatoriedade> criar)
    {
        leitor.ExigirChaves(parametros, parametrosPath, chave);
        string valor = leitor.TextoNaoVazio(parametros, chave, parametrosPath);
        return leitor.Falhou ? null : criar(valor);
    }

    private static PredicadoObrigatoriedade? LerListaDeParametro(
        LeitorEnvelope leitor,
        JsonObject parametros,
        string parametrosPath,
        string chave,
        Func<IReadOnlyList<string>, PredicadoObrigatoriedade> criar)
    {
        leitor.ExigirChaves(parametros, parametrosPath, chave);
        IReadOnlyList<string> valores = leitor.Textos(parametros, chave, parametrosPath);
        return leitor.Falhou ? null : criar(valores);
    }

    private static DocumentoObrigatorioParaModalidade? LerDocumentoObrigatorioParaModalidade(LeitorEnvelope leitor, JsonObject parametros, string parametrosPath)
    {
        leitor.ExigirChaves(parametros, parametrosPath, "modalidade", "tipoDocumento");
        string modalidade = leitor.TextoNaoVazio(parametros, "modalidade", parametrosPath);
        string tipoDocumento = leitor.TextoNaoVazio(parametros, "tipoDocumento", parametrosPath);
        return leitor.Falhou ? null : new DocumentoObrigatorioParaModalidade(modalidade, tipoDocumento);
    }

    private static ConcorrenciaDuplaObrigatoria? LerSemParametros(LeitorEnvelope leitor, JsonObject parametros, string parametrosPath)
    {
        leitor.ExigirChaves(parametros, parametrosPath);
        return leitor.Falhou ? null : new ConcorrenciaDuplaObrigatoria();
    }

    private static Customizado? LerCustomizado(LeitorEnvelope leitor, JsonObject parametros, string parametrosPath)
    {
        leitor.ExigirChaves(parametros, parametrosPath, "parametros");
        System.Text.Json.JsonElement parametrosDoPredicado = leitor.Valor(parametros, "parametros", parametrosPath);
        return leitor.Falhou ? null : new Customizado(parametrosDoPredicado);
    }
}
