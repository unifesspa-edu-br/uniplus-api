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
using Unifesspa.UniPlus.Selecao.IntegrationTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CatalogosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ItensDoChecklistDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

internal sealed record ContextoDoEnvelopeFechado(CascadingApiFactory Api, HttpClient Client, CatalogosSemeados Catalogos)
{
    internal const string Rota = "/api/selecao/processos-seletivos";

    public Guid ProcessoId { get; init; }

    public Task<HttpResponseMessage> CriarProcessoAsync(string nome) => EnviarAsync(
        HttpMethod.Post, Rota,
        new
        {
            nome,
            tipoProcessoOrigemId = Catalogos.TipoProcessoId,
            origemCandidatos = OrigemCandidatos.InscricaoPropria.Codigo(),
            unidadeAdministradoraOrigemId = Catalogos.UnidadeId,
            localidadeCodigoIbge = "1504208",
            localidadeNome = "Marabá",
            localidadeUf = "PA",
            identificadorLegivel = IdentificadoresDeTeste.NovoValor(),
        });

    public Task<HttpResponseMessage> PutEtapasAsync(object[] etapas) =>
        EnviarAsync(HttpMethod.Put, $"{Rota}/{ProcessoId}/etapas", etapas);

    public Task<HttpResponseMessage> PutAtendimentoEspecializadoAsync(
        IReadOnlyList<Guid> condicaoIds, IReadOnlyList<Guid> recursoIds, IReadOnlyList<Guid> tipoDeficienciaIds) =>
        EnviarAsync(
            HttpMethod.Put, $"{Rota}/{ProcessoId}/atendimento-especializado",
            new { condicaoIds, recursoIds, tipoDeficienciaIds });

    public Task<HttpResponseMessage> PutDistribuicaoVagasAsync()
    {
        object[] distribuicao =
        [
            DistribuicaoFederal(),
        ];

        return EnviarAsync(HttpMethod.Put, $"{Rota}/{ProcessoId}/distribuicao-vagas", distribuicao);
    }

    public Task<HttpResponseMessage> PutPreenchimentoDasVagasAsync()
    {
        Domain.ProcessosSeletivos.Vagas.PreenchimentoDeclarado preenchimento = PreenchimentoFederalDeTeste.Criar();
        return EnviarAsync(HttpMethod.Put, $"{Rota}/{ProcessoId}/preenchimento-das-vagas", new
        {
            regraDeOcupacao = new { codigo = RegraDeOcupacaoDasVagas.Lei12711.Codigo(), versao = "v1" },
            ordemDeOcupacao = preenchimento.Ordem,
            regraDoQuadroDeRemanejamento = new { codigo = RegraDoQuadroDeRemanejamento.Lei12711.Codigo(), versao = "v1" },
            regraDoMomentoDoRemanejamento = new { codigo = RegraDoMomentoDoRemanejamento.NaHora.Codigo(), versao = "v1" },
            quadroDeRemanejamento = preenchimento.Linhas,
        });
    }

    public Task<HttpResponseMessage> PutMotivoNaFaseAsync(Guid tipoFaseOrigemId, Guid motivoId) => EnviarAsync(
        HttpMethod.Put, LugaresDoProcessoDeTeste.RotaDaFase(ProcessoId, tipoFaseOrigemId, motivoId), new { justificativa = (string?)null });

    public Task<HttpResponseMessage> PutMotivoNaEtapaAsync(Guid etapaId, Guid motivoId) => EnviarAsync(
        HttpMethod.Put, LugaresDoProcessoDeTeste.RotaDaEtapa(ProcessoId, etapaId, motivoId), new { justificativa = (string?)null });

    public Task<HttpResponseMessage> PutOpcoesDeCursoAsync() => EnviarAsync(
        HttpMethod.Put, $"{Rota}/{ProcessoId}/opcoes-de-curso", new { numero = 1 });

    public Task<HttpResponseMessage> PutFadaAsync(Guid baseLegalDoFadaId) => EnviarAsync(
        HttpMethod.Put, $"{Rota}/{ProcessoId}/fada",
        new
        {
            aplica = true,
            regra = new { codigo = RegraDoFada.Multiplicativo.Codigo(), versao = "v1" },
            fator = 1.2000m,
            teto = 95.5000m,
            dadoElegibilidadeCodigo = FormularioDeTeste.DadoBooleanoDaInscricao,
            baseLegal = new { id = baseLegalDoFadaId },
        });

    public Task<HttpResponseMessage> PutProvaPresencialAsync() => EnviarAsync(
        HttpMethod.Put, $"{Rota}/{ProcessoId}/prova-presencial",
        new { temProvaPresencial = false, municipios = Array.Empty<object>() });

    public Task<HttpResponseMessage> PutTaxaInscricaoAsync() => EnviarAsync(
        HttpMethod.Put, $"{Rota}/{ProcessoId}/taxa-inscricao",
        new
        {
            cobra = false,
            valor = (decimal?)null,
            fundamentos = (string[]?)null,
        });

    public Task<HttpResponseMessage> PutReferenciaTemporalDadosAsync() => EnviarAsync(
        HttpMethod.Put, $"{Rota}/{ProcessoId}/referencia-temporal-dados",
        new { tipo = ReferenciaTipo.DataEspecifica.Codigo(), data = new DateOnly(2026, 1, 31) });

    public Task<HttpResponseMessage> PutCriteriosDesempateAsync(Guid objetivaId)
    {
        object[] criterios =
        [
            new { ordem = 1, regra = new { codigo = RegraDeDesempate.Idoso.Codigo(), versao = "v1" }, parametros = new { idadeMinima = 60 } },
            new { ordem = 2, regra = new { codigo = RegraDeDesempate.MaiorNotaNaEtapa.Codigo(), versao = "v1" }, parametros = new { etapaRef = objetivaId } },
            new { ordem = 3, regra = new { codigo = RegraDeDesempate.MaiorIdade.Codigo(), versao = "v1" } },
        ];

        return EnviarAsync(HttpMethod.Put, $"{Rota}/{ProcessoId}/criterios-desempate", criterios);
    }

    public Task<HttpResponseMessage> PutOpcoesDoDadoAsync(string dadoCodigo, object[] opcoes) =>
        EnviarAsync(HttpMethod.Put, $"{Rota}/{ProcessoId}/dados/{dadoCodigo}/opcoes", new { opcoes, quantidadeMaximaDeEscolhas = opcoes.Length });

    public Task<HttpResponseMessage> PutClassificacaoAsync(Guid objetivaId, string resolucaoPesoAreaEnem)
    {
        return EnviarAsync(
            HttpMethod.Put, $"{Rota}/{ProcessoId}/classificacao",
Classificacao(objetivaId, resolucaoPesoAreaEnem));
    }

    internal async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, string rota, object? corpo, bool idempotente = true, string? accept = null)
    {
        using HttpRequestMessage request = new(metodo, new Uri(rota, UriKind.Relative));
        if (corpo is not null)
        {
            request.Content = JsonContent.Create(corpo);
        }

        ConfigurarCabecalhos(request, idempotente, accept);

        return await Client.SendAsync(request).ConfigureAwait(false);
    }

    private object DistribuicaoFederal() =>
        new
        {
            ofertaCursoId = Catalogos.OfertaCursoId,
            vagasOfertadasBase = 60,
            percentualDaReservaLegal = 0.7500m,
            regraDistribuicaoCodigo = RegraDeDistribuicaoDeVagas.Lei12711.Codigo(),
            regraDistribuicaoVersao = "v1",
            regraAjusteCodigo = RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo(),
            regraAjusteVersao = "v1",
            referenciaReservaDemograficaId = Catalogos.ReferenciaReservaDemograficaId,
            modalidadeIds = Catalogos.ModalidadeIdPorCodigo.Values.ToArray(),
            quadro = Array.Empty<object>(),
        };


    private static object[] RegrasDeEliminacao(Guid objetivaId)
    {
        object[] regrasEliminacao =
        [
            new { regraCodigo = RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa.Codigo(), regraVersao = "v1", etapaRef = (Guid?)objetivaId, notaMinima = (decimal?)45.0000m, minimo = (decimal?)null },
            new { regraCodigo = RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem.Codigo(), regraVersao = "v1", etapaRef = (Guid?)null, notaMinima = (decimal?)null, minimo = (decimal?)400.0000m, areaCodigo = "REDACAO" },
            new { regraCodigo = RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem.Codigo(), regraVersao = "v1", etapaRef = (Guid?)null, notaMinima = (decimal?)null, minimo = (decimal?)null },
        ];

        return regrasEliminacao;
    }


    private static object Classificacao(Guid objetivaId, string resolucaoPesoAreaEnem) =>
        new
        {
            regraCalculoCodigo = RegraDeCalculoDaNota.MediaPonderada.Codigo(),
            regraCalculoVersao = "v1",
            regraArredondamentoCodigo = RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco.Codigo(),
            regraArredondamentoVersao = "v1",
            casasArredondamento = 3,
            regraOrdemAlocacaoCodigo = RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(),
            regraOrdemAlocacaoVersao = "v1",
            regrasEliminacao = RegrasDeEliminacao(objetivaId),
            baseadoEmEnem = true,
            resolucaoPesoAreaEnem,
            escalaNotaFinal = 1000m,
        };


    private static void ConfigurarCabecalhos(HttpRequestMessage request, bool idempotente, string? accept)
    {
        if (accept is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept", accept);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue(
            TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");

        if (idempotente)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        }
    }

}
