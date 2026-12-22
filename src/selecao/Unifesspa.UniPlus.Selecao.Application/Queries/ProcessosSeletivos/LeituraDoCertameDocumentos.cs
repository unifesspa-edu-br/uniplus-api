namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Nodes;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Leitura, no envelope congelado, das exigências de documentos: rótulo, aplicabilidade, obrigatoriedade, formatos, prazo
/// de emissão, validade e modelo editável, e os modelos congelados disponíveis no acervo. O
/// atendimento especializado tem leitura própria.
/// </summary>
internal static class LeituraDoCertameDocumentos
{
    private const string ExigenciaDeEnvio = "exigenciaDeEnvioChave";

    /// <summary>
    /// Só o que o candidato precisa para reunir documentos. Os blocos irmãos de
    /// <c>documentosExigidos</c> — obrigatoriedades legais, referência temporal dos dados e os
    /// metadados dos dados que condicionam cada exigência — não entram. <paramref name="incluir"/>
    /// recorta as exigências projetadas, como as da fase de um formulário; nulo quando a exigência
    /// não tem a forma que o recorte lê, o que recusa a leitura inteira em vez de omiti-la.
    /// <paramref name="acervo"/> dá o endereço do modelo publicado pelo ato da versão lida, e
    /// <paramref name="cronograma"/>, as fases e o fuso congelados na mesma versão, de onde saem as datas de referência.
    /// </summary>
    internal static bool TentarExigencias(
        JsonObject envelope,
        Func<JsonObject, bool?> incluir,
        IEnderecoNoAcervoPublico acervo,
        CronogramaCongelado cronograma,
        [NotNullWhen(true)] out List<ExigenciaDocumentalCertameDto>? exigencias)
    {
        exigencias = null;
        if (!TentarArrayDeExigencias(envelope, out JsonArray? array)
            || !TentarIncluidas(array, incluir, acervo, cronograma, out List<ExigenciaDocumentalCertameDto>? lidas))
        {
            return false;
        }

        exigencias = lidas;
        return true;
    }

    /// <summary>O arranjo <c>exigencias</c> do bloco público de documentos exigidos.</summary>
    internal static bool TentarArrayDeExigencias(JsonObject envelope, [NotNullWhen(true)] out JsonArray? array)
    {
        array = null;
        return PrimitivasDaProjecao.TentarObjeto(envelope, ProjecaoDoCertamePublicado.BlocoPublico("documentosExigidos"), out JsonObject? bloco)
            && PrimitivasDaProjecao.TentarArray(bloco, "exigencias", out array);
    }

    private static bool TentarIncluidas(
        JsonArray array,
        Func<JsonObject, bool?> incluir,
        IEnderecoNoAcervoPublico acervo,
        CronogramaCongelado cronograma,
        [NotNullWhen(true)] out List<ExigenciaDocumentalCertameDto>? exigencias)
    {
        exigencias = null;
        List<ExigenciaDocumentalCertameDto> lidas = [];
        foreach (JsonNode? item in array)
        {
            if (!TentarAcrescentar(item, array, incluir, acervo, cronograma, lidas))
            {
                return false;
            }
        }

        exigencias = lidas;
        return true;
    }

    private static bool TentarAcrescentar(
        JsonNode? item,
        JsonArray todas,
        Func<JsonObject, bool?> incluir,
        IEnderecoNoAcervoPublico acervo,
        CronogramaCongelado cronograma,
        List<ExigenciaDocumentalCertameDto> lidas)
    {
        if (!TentarExigencia(item, todas, acervo, cronograma, out JsonObject? bruta, out ExigenciaDocumentalCertameDto? exigencia)
            || incluir(bruta) is not { } incluida)
        {
            return false;
        }

        if (incluida)
        {
            lidas.Add(exigencia);
        }

        return true;
    }

    private static bool TentarExigencia(
        JsonNode? item,
        JsonArray todas,
        IEnderecoNoAcervoPublico acervo,
        CronogramaCongelado cronograma,
        [NotNullWhen(true)] out JsonObject? bruta,
        [NotNullWhen(true)] out ExigenciaDocumentalCertameDto? exigencia)
    {
        bruta = item as JsonObject;
        exigencia = null;
        return bruta is not null && TentarDoObjeto(bruta, todas, acervo, cronograma, out exigencia);
    }

    private static bool TentarDoObjeto(
        JsonObject objeto,
        JsonArray todas,
        IEnderecoNoAcervoPublico acervo,
        CronogramaCongelado cronograma,
        [NotNullWhen(true)] out ExigenciaDocumentalCertameDto? exigencia)
    {
        exigencia = null;
        if (!PrimitivasDaProjecao.TentarTexto(objeto, "tipoDocumentoNome", out string rotulo)
            || !PrimitivasDaProjecao.TentarCodigoComRotulo(objeto, "aplicabilidade", out CodigoComRotulo<Aplicabilidade>? aplicabilidade)
            || !PrimitivasDaProjecao.TentarBooleano(objeto, "obrigatorio", out bool obrigatorio)
            || !TentarFormatosDoEnvio(objeto, todas, out FormatosAceitosCertameDto? formatos)
            || !LeituraDoCertamePrazoEValidade.TentarPrazoEValidade(objeto, cronograma, out PrazoDeEmissaoCertameDto? prazo, out ValidadeDoDocumentoCertameDto? validade)
            || !TentarModelo(objeto, acervo, out ModeloDocumentalCertameDto? modelo))
        {
            return false;
        }

        exigencia = new ExigenciaDocumentalCertameDto(rotulo, aplicabilidade, obrigatorio, formatos, prazo, validade, modelo);
        return true;
    }

    private static bool TentarModelo(JsonObject exigencia, IEnderecoNoAcervoPublico acervo, out ModeloDocumentalCertameDto? modelo)
    {
        modelo = null;
        if (!exigencia.TryGetPropertyValue("modelo", out JsonNode? node)) return false;
        if (node is null) return true;
        if (node is not JsonObject objeto) return false;
        if (!PrimitivasDaProjecao.TentarIdentificador(objeto, "modeloId", out _)
            || !PrimitivasDaProjecao.TentarTexto(objeto, "nome", out string nome)
            || objeto["arquivos"] is not JsonArray arquivos
            || !TentarArquivosDoModelo(arquivos, acervo, out List<ArquivoDoModeloCertameDto> lidos)) return false;
        modelo = new(nome, lidos);
        return true;
    }

    private static bool TentarArquivosDoModelo(JsonArray arquivos, IEnderecoNoAcervoPublico acervo, out List<ArquivoDoModeloCertameDto> lidos)
    {
        lidos = [];
        foreach (JsonNode? item in arquivos)
        {
            if (item is not JsonObject arquivo || !PrimitivasDaProjecao.TentarCodigoComRotulo(arquivo, "formato", out CodigoComRotulo<FormatoDoArquivoDoModelo>? formato)
                || arquivo["tamanhoBytes"] is not JsonValue valor || !valor.TryGetValue<long>(out long tamanho) || tamanho <= 0
                || !PrimitivasDaProjecao.TentarTexto(arquivo, "chaveNoAcervo", out string chave)) return false;
            lidos.Add(new(formato, tamanho, acervo.De(chave)));
        }
        return true;
    }

    // O arquivo de quem indica outra exigência é enviado nela, e os formatos publicados são os dela.
    private static bool TentarFormatosDoEnvio(JsonObject exigencia, JsonArray todas, [NotNullWhen(true)] out FormatosAceitosCertameDto? formatos)
    {
        formatos = null;
        return TentarExigenciaDeEnvio(exigencia, todas, out JsonObject? deEnvio) && TentarFormatos(deEnvio, out formatos);
    }

    // Sem o vínculo, por a versão não o declarar ou por trazê-lo nulo, o envio é da própria exigência.
    private static bool TentarExigenciaDeEnvio(JsonObject exigencia, JsonArray todas, [NotNullWhen(true)] out JsonObject? deEnvio)
    {
        deEnvio = exigencia;
        if (!exigencia.ContainsKey(ExigenciaDeEnvio)) return true;
        if (!PrimitivasDaProjecao.TentarTextoOpcional(exigencia, ExigenciaDeEnvio, out string? indicada)) return false;
        if (indicada is null) return true;
        deEnvio = todas.OfType<JsonObject>().FirstOrDefault(outra => TemAChave(outra, indicada));
        return deEnvio is not null;
    }

    private static bool TemAChave(JsonObject exigencia, string procurada) =>
        PrimitivasDaProjecao.TentarTexto(exigencia, "chave", out string chave) && string.Equals(chave, procurada, StringComparison.Ordinal);

    /// <summary>
    /// Bicondicional do envelope: lista nula equivale a "qualquer formato". O tamanho máximo por
    /// formato fica fora — é limite de upload, não informação do edital.
    /// </summary>
    private static bool TentarFormatos(JsonObject exigencia, [NotNullWhen(true)] out FormatosAceitosCertameDto? formatos)
    {
        formatos = null;
        if (!PrimitivasDaProjecao.TentarObjeto(exigencia, "formatosPermitidos", out JsonObject? bloco)
            || !PrimitivasDaProjecao.TentarBooleano(bloco, "qualquer", out bool qualquer)
            || !bloco.TryGetPropertyValue("lista", out JsonNode? listaNode))
        {
            return false;
        }

        formatos = listaNode is null ? SemLista(qualquer) : ComLista(qualquer, listaNode);
        return formatos is not null;
    }

    /// <summary>
    /// A bicondicional é CONFERIDA, não só documentada: "aceita qualquer formato" com uma lista
    /// de formatos ao lado são duas afirmações contraditórias, e repassá-las publicaria a
    /// contradição num documento com efeito jurídico.
    /// </summary>
    private static FormatosAceitosCertameDto? SemLista(bool qualquer) => qualquer ? new FormatosAceitosCertameDto(true, null) : null;

    /// <summary>
    /// Lista VAZIA é a terceira forma contraditória: "não aceita qualquer formato" sem nenhum
    /// formato ao lado publicaria uma exigência que nenhum arquivo satisfaz.
    /// </summary>
    private static FormatosAceitosCertameDto? ComLista(bool qualquer, JsonNode listaNode) =>
        !qualquer
        && listaNode is JsonArray { Count: > 0 } array
        && PrimitivasDaProjecao.TentarItens<CodigoComRotulo<FormatoPermitido>>(array, TentarFormato, out List<CodigoComRotulo<FormatoPermitido>>? lista)
            ? new FormatosAceitosCertameDto(false, lista)
            : null;

    private static bool TentarFormato(JsonNode? item, [NotNullWhen(true)] out CodigoComRotulo<FormatoPermitido>? formato)
    {
        formato = null;
        if (item is not JsonObject entrada || !PrimitivasDaProjecao.TentarTexto(entrada, "formato", out string codigo)
            || !CatalogoDe<FormatoPermitido>.TentarObter(codigo, out FormatoPermitido valor))
        {
            return false;
        }

        formato = CodigoComRotulo<FormatoPermitido>.De(valor);
        return true;
    }


}
