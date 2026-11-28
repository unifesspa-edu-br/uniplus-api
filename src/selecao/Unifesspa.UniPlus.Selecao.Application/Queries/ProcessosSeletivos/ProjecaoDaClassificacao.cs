namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Projeta para o contrato REST a classificação do processo: a configuração de cálculo, eliminação e
/// pesos por área do ENEM, e os critérios de desempate.
/// </summary>
internal static class ProjecaoDaClassificacao
{
    internal static IReadOnlyList<CriterioDesempateDto> ProjetarCriteriosDeDesempate(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.CriteriosDesempate.OrderBy(static c => c.Ordem).Select(c => ProjetarCriterioDeDesempate(c, quantidades))];

    internal static ConfiguracaoClassificacaoDto? Projetar(ProcessoSeletivo processo) =>
        processo.Classificacao is { } classificacao
            ? new(
                classificacao.Id,
                ProjecaoDoProcessoSeletivo.Referencia(classificacao.RegraCalculo),
                classificacao.RegraArredondamento is { } arredondamento ? ProjecaoDoProcessoSeletivo.Referencia(arredondamento) : null,
                classificacao.CasasArredondamento,
                ProjecaoDoProcessoSeletivo.Referencia(classificacao.RegraOrdemAlocacao),
                [.. classificacao.RegrasEliminacao.Select(ProjetarRegraDeEliminacao)],
                Domain.ProcessosSeletivos.Vagas.RegrasDaDistribuicaoDeVagas.ConcorrenciaDuplaAplicavel(processo.Declaracao()),
                classificacao.BaseadoEmEnem,
                classificacao.ResolucaoPesoAreaEnem,
                ProjetarQuadroDePesos(classificacao),
                classificacao.EscalaNotaFinal)
            : null;

    private static CriterioDesempateDto ProjetarCriterioDeDesempate(CriterioDesempate criterio, QuantidadesDosDadosCitados quantidades) =>
        new(criterio.Id, criterio.Ordem, ProjecaoDoProcessoSeletivo.Referencia(criterio.Regra), ProjetarParametrosDoDesempate(criterio.Parametros, quantidades));

    private static ParametrosDoCriterioDesempateDto ProjetarParametrosDoDesempate(
        ParametrosCriterioDesempate parametros, QuantidadesDosDadosCitados quantidades) =>
        parametros switch
        {
            ParametrosDesempateMaiorNotaEtapa etapa => new(etapa.EtapaId, null, null, null, null, null),
            ParametrosDesempateIdoso idoso => new(null, idoso.IdadeMinima, null, null, null, null),
            ParametrosDesempatePredicadoFato predicado => new(
                null, null,
                predicado.Condicao.Fato,
                quantidades.Operador(predicado.Condicao.Fato, predicado.Condicao.Operador),
                ProjetarValorDaCondicao(predicado.Condicao.Valor),
                null),
            ParametrosDesempateMaiorNotaAreaEnem areaEnem => new(null, null, null, null, null, [.. areaEnem.Areas]),
            _ => new(null, null, null, null, null, null),
        };

    /// <summary>
    /// <c>CondicaoDnf.Valor</c> como texto JSON canônico, o mesmo formato de
    /// <see cref="CondicaoGatilhoDto.Valor"/>: as duas leituras carregam a mesma tripla
    /// (fato, operador, valor) e o mesmo PUT as recebe de volta.
    /// </summary>
    /// <remarks>
    /// Desachatar a string — devolver <c>PRETA</c> em vez de <c>"PRETA"</c> — perdia o tipo no
    /// ida-e-volta: um valor de texto <c>"18"</c> voltava como <c>18</c> e era reinterpretado
    /// como número na gravação seguinte, mudando qual ramo da matriz operador × domínio o
    /// validaria.
    /// </remarks>
    private static string ProjetarValorDaCondicao(JsonElement valor) => valor.GetRawText();

    private static IReadOnlyList<GrupoPesoAreaEnemCongeladoDto> ProjetarQuadroDePesos(ConfiguracaoClassificacao classificacao) =>
        [.. classificacao.QuadroPesoAreaEnem
            .OrderBy(static g => g.GrupoAreaEnem.Codigo, StringComparer.Ordinal)
            .Select(ProjetarGrupoDePesos)];

    private static GrupoPesoAreaEnemCongeladoDto ProjetarGrupoDePesos(GrupoPesoAreaEnemCongelado g) => new(
        new GrupoAreaEnemSnapshotDto(g.GrupoAreaEnem.Codigo, g.GrupoAreaEnem.Rotulo),
        g.BaseLegal,
        [.. g.Areas
            .OrderBy(static a => a.Codigo, StringComparer.Ordinal)
            .Select(static a => new AreaPesoAreaEnemCongeladaDto(a.Codigo, a.Rotulo, a.Peso, a.Corte))]);

    private static RegraEliminacaoDto ProjetarRegraDeEliminacao(RegraEliminacao regra)
    {
        ReferenciaRegraDto referenciaRegra = ProjecaoDoProcessoSeletivo.Referencia(regra.Regra);

        return regra.Parametros switch
        {
            ParametrosEliminacaoPorNotaMinimaNaEtapa parametros => new RegraEliminacaoDto(regra.Id, referenciaRegra, parametros.EtapaId, parametros.NotaMinima, null, null),
            ParametrosEliminacaoPorAusenciaNaEtapa parametros => new RegraEliminacaoDto(regra.Id, referenciaRegra, parametros.EtapaId, null, null, null),
            ParametrosEliminacaoPorCorteEmAreaDoEnem parametros => new RegraEliminacaoDto(regra.Id, referenciaRegra, null, null, parametros.Minimo, parametros.AreaCodigo),
            _ => new RegraEliminacaoDto(regra.Id, referenciaRegra, null, null, null, null),
        };
    }
}
