namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Projeta no envelope o cronograma: fases, produtos, bancas requeridas, regras de recurso e regra de homologação das inscrições.
/// </summary>
internal static class SerializacaoDoCronograma
{
    internal static JsonObject SerializarCronogramaFases(ProcessoSeletivo processo, ConferenciasDasBancasPorChave conferencias)
    {
        OrigemCandidatos origem = processo.Identidade.Conferida().OrigemCandidatos;
        JsonObject objeto = new() { ["origemCandidatos"] = origem.Codigo(), ["fases"] = SerializarFasesCronograma(processo, conferencias) };
        ContextoDosRotulos.Acrescentar(objeto, "origemCandidatos", origem);
        return objeto;
    }

    private static JsonArray SerializarFasesCronograma(ProcessoSeletivo processo, ConferenciasDasBancasPorChave conferencias) =>
        new([.. processo.CronogramaFases
            .Select(fase => (JsonNode)SerializarFase(fase, conferencias))]);

    internal static JsonObject SerializarFase(FaseCronograma fase, ConferenciasDasBancasPorChave conferencias)
    {
        JsonObject item = new() { ["id"] = fase.Id, ["chave"] = fase.Chave.Valor, ["bancasRequeridas"] = SerializarBancasRequeridas(fase, conferencias) };
        AcrescentarOrigemDoTipoDeFase(item, fase);
        AcrescentarDecisoesDeCronograma(item, fase);
        AcrescentarPublicacoes(item, fase);
        AssinantesDaFaseNoRegistroPublicado.Escrever(item, fase.Assinantes);

        return item;
    }

    private static void AcrescentarOrigemDoTipoDeFase(JsonObject item, FaseCronograma fase)
    {
        item["tipoFaseOrigemId"] = fase.TipoFaseOrigemId;
        item["codigo"] = HashCanonicalComputer.NormalizeNfc(fase.Codigo);
        item["tipoFaseNome"] = HashCanonicalComputer.NormalizeNfc(fase.TipoFaseNome);
        item["origemData"] = fase.OrigemData.Codigo();
        ContextoDosRotulos.Acrescentar(item, "origemData", fase.OrigemData);
        item["agrupaEtapas"] = fase.AgrupaEtapas;
        item["permitePedidoDeReenvio"] = fase.PermitePedidoDeReenvio;
        item["coletaInscricao"] = fase.ColetaInscricao;
        item["coletaSolicitacaoIsencao"] = fase.ColetaSolicitacaoIsencao;
        item["organizadaEmChamadas"] = fase.OrganizadaEmChamadas;
    }

    private static void AcrescentarDecisoesDeCronograma(JsonObject item, FaseCronograma fase)
    {
        item["referenciaTemporalDosDados"] = fase.ReferenciaTemporalDosDados is { } referencia ? SerializacaoDaReferenciaTemporal.Serializar(referencia) : null;
        item["etapaDePreAnaliseChave"] = fase.EtapaDePreAnaliseChave;
        item["ordem"] = fase.Ordem;
        item["noMesmoMomentoDaAnterior"] = fase.NoMesmoMomentoDaAnterior;
        item["inicio"] = fase.Inicio is { } inicio ? HashCanonicalComputer.SerializeInstantCanonical(inicio) : null;
        item["fim"] = fase.Fim is { } fim ? HashCanonicalComputer.SerializeInstantCanonical(fim) : null;
        item["unidadeResponsavel"] = fase.UnidadeResponsavel is { } unidade ? SerializarUnidadeResponsavel(unidade) : null;
    }

    private static void AcrescentarPublicacoes(JsonObject item, FaseCronograma fase)
    {
        item["publicacoesPrevistas"] = SerializarProdutosDaFase(fase);
        item["regraRecurso"] = fase.RegraRecurso is { } regraRecurso ? SerializarRegraRecursoFase(regraRecurso) : null;
        item["tiposDeDecisao"] = TiposDeDecisaoNoEnvelope.Serializar(fase.TiposDeDecisao);
        TiposDeDecisaoNoEnvelope.AcrescentarContexto(item, "tiposDeDecisao", fase.TiposDeDecisao);
        item[RegraDeHomologacaoNoEnvelope.Chave] = fase.RegraDeHomologacao is { } regraDeHomologacao
            ? RegraDeHomologacaoNoEnvelope.Serializar(regraDeHomologacao)
            : null;
    }

    private static JsonObject SerializarUnidadeResponsavel(UnidadeResponsavelSnapshot unidade) => new()
    {
        ["origemId"] = unidade.OrigemId,
        ["codigo"] = HashCanonicalComputer.NormalizeNfc(unidade.Codigo),
        ["sigla"] = HashCanonicalComputer.NormalizeNfc(unidade.Sigla),
        ["nome"] = HashCanonicalComputer.NormalizeNfc(unidade.Nome),
    };

    private static JsonArray SerializarProdutosDaFase(FaseCronograma fase)
    {
        IOrderedEnumerable<ProdutoDaFase> ordenados = OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos);

        return new JsonArray([.. ordenados.Select(static p => (JsonNode)SerializarProduto(p))]);
    }

    private static JsonObject SerializarProduto(ProdutoDaFase produto)
    {
        JsonObject objeto = new()
        {
            ["id"] = produto.Id,
            ["atoCodigo"] = HashCanonicalComputer.NormalizeNfc(produto.AtoCodigo),
            ["papel"] = produto.Papel?.Codigo(),
        };
        ContextoDosRotulos.Acrescentar(objeto, "papel", produto.Papel);
        BancasDaPublicacaoPrevistaNoEnvelope.Escrever(objeto, produto);
        return objeto;
    }

    private static JsonArray SerializarBancasRequeridas(FaseCronograma fase, ConferenciasDasBancasPorChave conferencias)
    {
        IOrderedEnumerable<(BancaRequerida Banca, JsonObject Item)> ordenadas = OrdemDaConfiguracao
            .BancasDaFase(fase.BancasRequeridas.Select(banca => (Banca: banca, Item: SerializarBancaRequerida(banca, conferencias.Buscar(banca.Chave) ?? new(banca.Chave, null, [])))), static par => par.Banca);

        return new JsonArray([.. ordenadas.Select(static par => (JsonNode)par.Item)]);
    }

    private static JsonObject SerializarBancaRequerida(BancaRequerida banca, ConferenciaDaBancaDeclarada conferencia)
    {
        JsonObject item = new()
        {
            ["id"] = banca.Id,
            ["chave"] = banca.Chave.Valor,
            ["posicaoNoTipo"] = banca.PosicaoNoTipo,
            ["regraDeDeliberacao"] = RegraDeDeliberacaoNoEnvelope.Serializar(banca.RegraDeDeliberacao),
            ["candidatosAtendidos"] = SerializarCandidatosAtendidos(banca),
        };
        item["consequenciaDaAusencia"] = banca.ConsequenciaDaAusencia?.Codigo();
        ContextoDosRotulos.Acrescentar(item, "consequenciaDaAusencia", banca.ConsequenciaDaAusencia);
        DeclaracoesOpcionaisDaBancaNoEnvelope.Escrever(item, banca, conferencia);
        TipoDeBancaNoEnvelope.Serializar(item, banca.Tipo);

        return item;
    }

    private static JsonArray SerializarCandidatosAtendidos(BancaRequerida banca)
    {
        IOrderedEnumerable<CategoriaJulgada> ordenadas = OrdemDaConfiguracao.CandidatosAtendidos(banca.CandidatosAtendidos);

        return new JsonArray([.. ordenadas.Select(static c => (JsonNode)new JsonObject
        {
            ["categoriaDocumentoOrigemId"] = c.CategoriaDocumentoOrigemId,
            ["codigo"] = HashCanonicalComputer.NormalizeNfc(c.Codigo),
            ["nome"] = HashCanonicalComputer.NormalizeNfc(c.Nome),
        })]);
    }

    internal static JsonObject SerializarRegraRecursoFase(RegraRecursoFase regraRecurso) => new()
    {
        ["regra"] = EscritaCanonica.SerializarReferenciaRegra(regraRecurso.Regra),
        ["publicacaoDeReferenciaId"] = regraRecurso.ProdutoAncoraId,
        ["parametros"] = SerializarParametrosRegraPrazoRecurso(regraRecurso.Parametros),
        ["procedimentos"] = SerializacaoDosProcedimentosDeRecurso.Serializar(regraRecurso.Procedimentos),
    };

    internal static JsonObject SerializarParametrosRegraPrazoRecurso(ParametrosRegraPrazoRecurso parametros)
    {
        JsonObject objeto = ParametrosDoPrazo(parametros);
        ContextoDosRotulos.Acrescentar(objeto, "prazoUnidade", parametros.PrazoDeInterposicao.Unidade);
        ContextoDosRotulos.Acrescentar(objeto, "prazoSegundaInstanciaUnidade", parametros.PrazoDaSegundaInstancia?.Unidade);
        ContextoDosRotulos.Acrescentar(objeto, "efeitoSuspensivo", parametros.EfeitoSuspensivo);
        ContextoDosRotulos.Acrescentar(objeto, "quemPodeRecorrer", parametros.QuemPodeRecorrer);
        ContextoDosRotulos.Acrescentar(objeto, "guardaDaVaga", parametros.GuardaDaVaga);
        FormaDeAberturaDoRecursoNoEnvelope.Escrever(objeto, parametros.FormaDeAbertura);
        return objeto;
    }

    private static JsonObject ParametrosDoPrazo(ParametrosRegraPrazoRecurso parametros) => new()
    {
        ["prazoValor"] = Valor(parametros.PrazoDeInterposicao),
        ["prazoUnidade"] = parametros.PrazoDeInterposicao.Unidade.Codigo(),
        ["admiteInstanciaSuperior"] = parametros.AdmiteInstanciaSuperior,
        ["prazoSegundaInstanciaValor"] = parametros.PrazoDaSegundaInstancia is { } segunda ? Valor(segunda) : null,
        ["prazoSegundaInstanciaUnidade"] = parametros.PrazoDaSegundaInstancia?.Unidade.Codigo(),
        ["efeitoSuspensivo"] = parametros.EfeitoSuspensivo.Codigo(),
        ["quemPodeRecorrer"] = parametros.QuemPodeRecorrer.Codigo(),
        ["guardaDaVaga"] = parametros.GuardaDaVaga.Codigo(),
        ["formularioCodigo"] = parametros.FormularioCodigo?.Valor,
    };

    private static string Valor(PrazoDoRecurso prazo) =>
        HashCanonicalComputer.SerializeDecimalCanonical(prazo.Valor, EscritaCanonica.EscalaPadrao);
}
