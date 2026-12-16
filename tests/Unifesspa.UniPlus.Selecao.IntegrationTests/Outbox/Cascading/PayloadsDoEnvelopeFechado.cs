namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CatalogosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ItensDoChecklistDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

internal static class PayloadsDoEnvelopeFechado
{
    // ══════════════════════════════════════════════════════════════════════════════
    // Payloads das dimensões — um método por dimensão, na ordem topológica do plano §4.2
    // ══════════════════════════════════════════════════════════════════════════════

    internal static readonly Guid TipoEtapaProvaObjetivaOrigemId = new("019fee1e-7000-7000-8000-000000000001");
    internal static readonly Guid TipoEtapaRedacaoOrigemId = new("019fee1e-7000-7000-8000-000000000002");
    internal static readonly Guid TipoEtapaEntrevistaOrigemId = new("019fee1e-7000-7000-8000-000000000003");

    internal static object[] EtapasIniciais(Guid tipoBancaId) =>
    [
        new { nome = "Prova Objetiva", carater = CaraterEtapa.Ambas.Codigo(), tipoEtapaOrigemId = TipoEtapaProvaObjetivaOrigemId, peso = 3.5000m, notaMinima = 40.0000m, notaMaxima = 100m, formaDeAvaliacao = "OBJETIVA", ordem = 1, faseCodigo = "AVALIACAO", condicaoDoPublico = PublicoAmpla(), produtos = Array.Empty<object>(), bancas = Array.Empty<object>(), recursos = Array.Empty<object>() },
        new { nome = "Redação", carater = CaraterEtapa.Classificatoria.Codigo(), tipoEtapaOrigemId = TipoEtapaRedacaoOrigemId, peso = 2.2500m, notaMinima = (decimal?)null, notaMaxima = 100m, formaDeAvaliacao = "HUMANA", passoDoLancamento = 0.5000m, regraConsolidacaoCodigo = RegraDeApuracaoDaAvaliacao.CorrecaoIndependente.Codigo(), regraConsolidacaoVersao = "v1", ordem = 2, faseCodigo = "AVALIACAO", condicaoDoPublico = PublicoAmpla(), produtos = Array.Empty<object>(), bancas = new object[] { BancaDoTipo(tipoBancaId, todasModalidades: true) }, recursos = Array.Empty<object>(), tiposDeDecisao = new[] { "ANALISE_DOCUMENTAL" } },
        new { nome = "Entrevista", carater = CaraterEtapa.Eliminatoria.Codigo(), tipoEtapaOrigemId = TipoEtapaEntrevistaOrigemId, peso = (decimal?)null, notaMinima = 60.0000m, notaMaxima = 100m, formaDeAvaliacao = "OBJETIVA", ordem = 3, faseCodigo = "AVALIACAO", condicaoDoPublico = PublicoAmpla(), produtos = Array.Empty<object>(), bancas = Array.Empty<object>(), recursos = Array.Empty<object>() },
    ];

    internal static object PublicoAmpla() => new[] { new[] { new { dado = "MODALIDADE", operador = "IGUAL", valor = ModalidadesFederaisLei12711.Ac } } };

    internal static object RegraDeDeliberacaoDaBanca() => new
    {
        modo = "COLEGIADA_COM_VOTACAO",
        integrantes = 3,
        suplentes = 0,
        quorum = 2,
        criterio = "MAIORIA_SIMPLES",
        desempate = "VOTO_DA_PRESIDENCIA",
        encerramento = "PRESIDENCIA_NO_QUORUM",
    };

    internal static object[] CronogramaDeFases(CatalogosSemeados catalogos) =>
    [
        FaseDeInscricao(catalogos),
        FaseDeResultado(catalogos),
        FaseDeAvaliacao(catalogos),
    ];

    internal static object FaseDeInscricao(CatalogosSemeados catalogos) => new
    {
        ordem = 1,
        tipoFaseId = catalogos.FaseInscricaoId,
        inicio = new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.Zero),
        fim = new DateTimeOffset(2026, 3, 20, 23, 59, 59, TimeSpan.Zero),
        produtos = Array.Empty<object>(),
        noMesmoMomentoDaAnterior = false,
        bancasRequeridas = Array.Empty<object>(),
        regraRecurso = (object?)null,
        unidadeResponsavelId = catalogos.UnidadeId,
    };

    // A fase publica preliminar e definitiva da mesma matéria, com o mesmo tipo de ato, e por isso
    // fecha o próprio ciclo de recurso. O tipo é semeado à parte de TiposDeAtoSeeder,
    // que só cobre os atos de abertura e de retificação.
    internal static object FaseDeResultado(CatalogosSemeados catalogos) => new
    {
        ordem = 2,
        tipoFaseId = catalogos.FaseDeResultadoId,
        inicio = new DateTimeOffset(2026, 3, 25, 0, 0, 0, TimeSpan.Zero),
        fim = new DateTimeOffset(2026, 3, 25, 18, 0, 0, TimeSpan.Zero),
        produtos = ProdutosDoResultado(),
        noMesmoMomentoDaAnterior = false,
        bancasRequeridas = new object[] { BancaDoTipo(catalogos.TipoBancaId, todasModalidades: true), BancaDoTipo(catalogos.TipoBancaDeHomologacaoId, todasModalidades: true) },
        regraRecurso = (object?)null,
        regraDeHomologacao = RegraDeHomologacaoDoResultado(),
        tiposDeDecisao = new[] { TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(), TipoMotivoDeDecisao.AnaliseDocumental.Codigo() },
        unidadeResponsavelId = catalogos.UnidadeId,
    };

    // A fase que publica o resultado homologa as inscrições: aponta o resultado dela e confirma o retorno do INEP, com o motivo desfavorável escolhido na fase.
    internal static object RegraDeHomologacaoDoResultado() => new
    {
        resultadoAtoCodigo = CodigoAtoResultado,
        alternativas = new[]
        {
            new
            {
                condicoes = new[]
                {
                    new { tipo = "RESULTADO_NO_RETORNO_DO_INEP", edicaoDoExame = 2026, motivoDesfavoravelCodigo = HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, enquadramento = (object?)null },
                },
            },
        },
    };

    internal static object[] ProdutosDoResultado() =>
    [
        new { atoCodigo = CodigoAtoResultado, papel = "PRELIMINAR" },
        new { atoCodigo = CodigoAtoResultado, papel = "DEFINITIVO" },
    ];

    internal static JsonObject RegraDeRecursoAncoradaNoResultado() => new()
    {
        ["regraCodigo"] = RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(),
        ["regraVersao"] = "v1",
        ["prazoValor"] = 1.1m,
        ["prazoUnidade"] = "HORAS",
        ["atoAncoraCodigo"] = CodigoAtoResultado,
        ["admiteInstanciaSuperior"] = true,
        ["prazoSegundaInstanciaValor"] = 2.1234m,
        ["prazoSegundaInstanciaUnidade"] = "HORAS",
        ["efeitoSuspensivo"] = "SEM_EFEITO_SUSPENSIVO",
        ["quemPodeRecorrer"] = "TODOS_OS_PARTICIPANTES_DO_ATO",
    };

    internal static object BancaDoTipo(Guid tipoBancaId, bool todasModalidades = false) => new
    {
        tipoBancaId,
        modalidadesDaConvocacao = todasModalidades ? new[] { ModalidadesFederaisLei12711.Ac }.Concat(ModalidadesFederaisLei12711.Codigos).ToArray() : [ModalidadesFederaisLei12711.Ac],
        categoriasDocumentoIds = Array.Empty<Guid>(),
        regraDeDeliberacao = RegraDeDeliberacaoDaBanca(),
    };

    // A etapa pontuada exige a fase que agrupa etapas no mesmo cronograma. No catálogo fechado,
    // só a avaliação tem esse sinalizador — e ela não publica ato.
    internal static object FaseDeAvaliacao(CatalogosSemeados catalogos) => new
    {
        ordem = 3,
        tipoFaseId = catalogos.FaseAvaliacaoId,
        inicio = new DateTimeOffset(2026, 3, 22, 8, 0, 0, TimeSpan.Zero),
        fim = new DateTimeOffset(2026, 3, 22, 18, 0, 0, TimeSpan.Zero),
        produtos = Array.Empty<object>(),
        noMesmoMomentoDaAnterior = false,
        bancasRequeridas = Array.Empty<object>(),
        regraRecurso = (object?)null,
        unidadeResponsavelId = catalogos.UnidadeId,
    };
    internal static object[] DadosColetados() =>
    [
        FormularioDeInscricaoHttp.Item(
            "BAIXA_RENDA", 0, "Baixa renda", TipoDeCampo.SimOuNao.Codigo(),
            exibicao: new[] { new[] { new { dado = "COR_RACA", @operador = Operador.Igual.Codigo(), valor = "PRETA" } } }),
        FormularioDeInscricaoHttp.Item("EDICOES_DO_ENEM", 1, "Quais edições do ENEM você vai usar?", TipoDeCampo.EscolhaMultipla.Codigo()),
        .. PerguntasDaReserva(),
    ];

    private static IEnumerable<object> PerguntasDaReserva()
    {
        string[] perguntas =
            ["CONCORRER_EP", "PCD", "CONCORRER_PCD", "INDIGENA", "QUILOMBOLA", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA"];
        return perguntas.Select(static (dado, indice) =>
            FormularioDeInscricaoHttp.Item(dado, indice + 2, dado, TipoDeCampo.SimOuNao.Codigo()));
    }

    internal static object[] RegrasDeDerivacao() =>
    [
        new
        {
            codigoDado = "EGRESSO_ESCOLA_PUBLICA",
            regras = new object[] { new { ordem = 0, contribui = (string?)null,
                quando = new[] { new[] { new { dado = "COR_RACA", @operador = Operador.Igual.Codigo(), valor = "PRETA" } } } } },
        },
    ];

    internal static object Cascata() => new
    {
        regraCodigo = CriterioDeRemanejamento.OrdemDaLei12711.Codigo(),
        regraVersao = "v1",
        fallbackCodigo = ModalidadesFederaisLei12711.Ac,
        destinos = DestinosDaCascata(),
    };

    private static object[] DestinosDaCascata() =>
        [.. ModalidadesFederaisLei12711.Codigos.SelectMany(static origem =>
            ModalidadesFederaisLei12711.Codigos.Where(destino => destino != origem)
                .Select((destino, indice) => (object)new
                {
                    modalidadeOrigemCodigo = origem, ordem = indice + 1, modalidadeDestinoCodigo = destino,
                }))];
}
