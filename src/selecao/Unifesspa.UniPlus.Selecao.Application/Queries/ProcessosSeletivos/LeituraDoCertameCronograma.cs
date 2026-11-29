namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Domain.Entities;
using Domain.Enums;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Leitura, no envelope congelado, das etapas e do cronograma de fases.
/// </summary>
internal static class LeituraDoCertameCronograma
{
    internal static bool TentarEtapas(JsonObject envelope, [NotNullWhen(true)] out List<EtapaCertameDto>? etapas)
    {
        etapas = null;
        return PrimitivasDaProjecao.TentarArray(envelope, ProjecaoDoCertamePublicado.BlocoPublico("etapas"), out JsonArray? array)
            && PrimitivasDaProjecao.TentarItens<EtapaCertameDto>(array, TentarEtapa, out etapas);
    }

    private static bool TentarEtapa(JsonNode? item, [NotNullWhen(true)] out EtapaCertameDto? etapaLida)
    {
        etapaLida = null;
        return item is JsonObject etapa
            && TentarIdentificacaoDaEtapa(etapa, out IdentificacaoDaEtapaLida? identificacao)
            && TentarEtapaIdentificada(etapa, identificacao, out etapaLida);
    }

    private static bool TentarIdentificacaoDaEtapa(JsonObject etapa, [NotNullWhen(true)] out IdentificacaoDaEtapaLida? lida)
    {
        lida = null;
        if (!PrimitivasDaProjecao.TentarTexto(etapa, "nome", out string nome)
            || !PrimitivasDaProjecao.TentarCodigoComRotulo(etapa, "carater", out CodigoComRotulo<CaraterEtapa>? carater)
            || !PrimitivasDaProjecao.TentarObjeto(etapa, "tipoEtapa", out JsonObject? tipoEtapaNode)
            || !LeituraDoCertameEdital.TentarTipoNomeado(tipoEtapaNode, out TipoCatalogadoCertameDto? tipoEtapa))
        {
            return false;
        }

        lida = new IdentificacaoDaEtapaLida(nome, carater, tipoEtapa);
        return true;
    }

    private static bool TentarEtapaIdentificada(
        JsonObject etapa, IdentificacaoDaEtapaLida identificacao, [NotNullWhen(true)] out EtapaCertameDto? etapaLida)
    {
        etapaLida = null;
        if (!PrimitivasDaProjecao.TentarTextoOpcional(etapa, "peso", out string? peso)
            || !PrimitivasDaProjecao.TentarTextoOpcional(etapa, "notaMinima", out string? notaMinima)
            || !PrimitivasDaProjecao.TentarInteiroOpcional(etapa, "ordem", out int? ordem)
            || !PrimitivasDaProjecao.TentarTextoOpcional(etapa, "faseCodigo", out string? faseCodigo)
            || !PrimitivasDaProjecao.TentarInstanteOpcional(etapa, "inicio", out DateTimeOffset? inicio)
            || !PrimitivasDaProjecao.TentarInstanteOpcional(etapa, "fim", out DateTimeOffset? fim))
        {
            return false;
        }

        etapaLida = new EtapaCertameDto(
            identificacao.Nome, identificacao.Carater, identificacao.Tipo, peso, notaMinima, ordem, faseCodigo, inicio, fim);
        return true;
    }

    internal static bool TentarCronograma(
        JsonObject envelope,
        [NotNullWhen(true)] out CodigoComRotulo<OrigemCandidatos>? origemCandidatos,
        [NotNullWhen(true)] out List<FaseCronogramaCertameDto>? fases)
    {
        origemCandidatos = null;
        fases = null;

        if (!PrimitivasDaProjecao.TentarObjeto(envelope, ProjecaoDoCertamePublicado.BlocoPublico("cronogramaFases"), out JsonObject? bloco)
            || !PrimitivasDaProjecao.TentarCodigoComRotulo(bloco, "origemCandidatos", out CodigoComRotulo<OrigemCandidatos>? origem)
            || !PrimitivasDaProjecao.TentarArray(bloco, "fases", out JsonArray? array)
            || !PrimitivasDaProjecao.TentarItens<FaseCronogramaCertameDto>(array, TentarFase, out List<FaseCronogramaCertameDto>? lidas))
        {
            return false;
        }

        origemCandidatos = origem;
        fases = lidas;
        return true;
    }

    private static bool TentarFase(JsonNode? item, [NotNullWhen(true)] out FaseCronogramaCertameDto? faseLida)
    {
        faseLida = null;
        if (item is not JsonObject fase
            || !TentarPosicaoEPeriodo(fase, out int ordem, out string codigo, out DateTimeOffset? inicio, out DateTimeOffset? fim)
            || !TentarMarcasDoTipo(fase, out bool coletaInscricao, out bool coletaIsencao, out bool permitePedidoDeReenvio))
        {
            return false;
        }

        faseLida = new FaseCronogramaCertameDto(ordem, codigo, inicio, fim, coletaInscricao, coletaIsencao, permitePedidoDeReenvio);
        return true;
    }

    private static bool TentarPosicaoEPeriodo(
        JsonObject fase, out int ordem, out string codigo, out DateTimeOffset? inicio, out DateTimeOffset? fim)
    {
        codigo = string.Empty;
        inicio = null;
        fim = null;
        return PrimitivasDaProjecao.TentarInteiro(fase, "ordem", out ordem)
            && PrimitivasDaProjecao.TentarTexto(fase, "codigo", out codigo)
            && PrimitivasDaProjecao.TentarInstanteOpcional(fase, "inicio", out inicio)
            && PrimitivasDaProjecao.TentarInstanteOpcional(fase, "fim", out fim);
    }

    private static bool TentarMarcasDoTipo(JsonObject fase, out bool coletaInscricao, out bool coletaIsencao, out bool permitePedidoDeReenvio)
    {
        coletaIsencao = false;
        permitePedidoDeReenvio = false;
        return PrimitivasDaProjecao.TentarBooleano(fase, "coletaInscricao", out coletaInscricao)
            && PrimitivasDaProjecao.TentarBooleano(fase, "coletaSolicitacaoIsencao", out coletaIsencao)
            && PrimitivasDaProjecao.TentarBooleano(fase, "permitePedidoDeReenvio", out permitePedidoDeReenvio);
    }

    private sealed record IdentificacaoDaEtapaLida(string Nome, CodigoComRotulo<CaraterEtapa> Carater, TipoCatalogadoCertameDto Tipo);
}
