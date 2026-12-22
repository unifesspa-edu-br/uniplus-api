namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma etapa com dois resultados preliminares, cada um com o seu recurso, publicada pelo endpoint em cada convenção de contagem: o
/// que o edital declara chega, pela versão publicada, ao prazo gravado de cada ato.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PrazosDaEtapaPorConvencaoEndpointTests(CascadingFixture fixture)
{
    private const string PrimeiroTipo = DadosDoAtoDeTeste.TipoResultado;
    private const string SegundoTipo = DadosDoAtoDeTeste.TipoResultadoDaClassificacao;
    private const decimal DiasDoPrimeiro = 1m;
    private const decimal DiasDoSegundo = 3m;

    [Theory(DisplayName = "Cada resultado preliminar da etapa grava o prazo do seu recurso, na convenção que o edital declara")]
    [InlineData(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial)]
    [InlineData(ConvencaoDeContagemDoPrazo.HorasUteisDesdeOEventoInicial)]
    [InlineData(ConvencaoDeContagemDoPrazo.AvancaDataUtil)]
    public async Task DoisPreliminaresDaEtapa_GravamOPrazoDeCadaRecurso(ConvencaoDeContagemDoPrazo convencao)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid processoId = await PublicarOProcessoAsync(client, convencao);

        Guid primeiro = await PublicarOPreliminarAsync(client, processoId, PrimeiroTipo);
        Guid segundo = await PublicarOPreliminarAsync(client, processoId, SegundoTipo);

        IReadOnlyList<PrazoGravado> prazos = await PrazosDeRecursoNoBanco.DoProcessoAsync(fixture.Factory.Services, processoId);
        prazos.Should().HaveCount(2);
        ConferirPeriodo(prazos.Single(prazo => prazo.AtoId == primeiro), convencao, DiasDoPrimeiro);
        ConferirPeriodo(prazos.Single(prazo => prazo.AtoId == segundo), convencao, DiasDoSegundo);
    }

    private static void ConferirPeriodo(PrazoGravado gravado, ConvencaoDeContagemDoPrazo convencao, decimal dias)
    {
        PeriodoDoPrazoDeRecurso esperado = ContagemDoPrazoDeRecurso.Calcular(
            gravado.InicioDaAdmissao, convencao, new PrazoDoRecurso(dias, UnidadePrazo.DiasUteis), DiasUteisDeMaraba()).Value;

        new PeriodoDoPrazoDeRecurso(gravado.InicioDaAdmissao, gravado.InicioDaContagem, gravado.FimExclusivo).Should().Be(esperado);
    }

    /// <summary>Os dias úteis do calendário que o preparo do processo de teste deixa vigente no cadastro.</summary>
    private static DiasUteisDaLocalidade DiasUteisDeMaraba() => DiasUteisDaLocalidade.De(
        CalendarioDiasUteisCongelado.Criar(
            Guid.CreateVersion7(), "1",
            CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31)).Value,
            [DiaNaoUtilCongelado.Criar(new DateOnly(2027, 1, 1), "NACIONAL", null, null, null).Value!]).Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
        TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));

    private async Task<Guid> PublicarOProcessoAsync(HttpClient client, ConvencaoDeContagemDoPrazo convencao)
    {
        (Guid processoId, Guid documentoId) = await SemearAsync(convencao);
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documentoId);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());

        return processoId;
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync(ConvencaoDeContagemDoPrazo convencao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ReferenciaRegra contagem = await RegraDoCatalogoAsync(banco, convencao.Codigo());
        ReferenciaRegra prazo = await RegraDoCatalogoAsync(banco, RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo());
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            banco,
            new OpcoesDoProcessoSeletivoPublicavel
            {
                Nome = $"{convencao} {Guid.CreateVersion7()}",
                Complementar = declarado => DeclararRecursosDaEtapa(declarado, contagem, prazo),
            });

        return (processo.Id, documento.Id);
    }

    private static async Task<ReferenciaRegra> RegraDoCatalogoAsync(UniPlusDbContext banco, string codigo) =>
        (await banco.Set<RegraCatalogo>().SingleAsync(regra => regra.Codigo == codigo && regra.Versao == "v1")).Referencia();

    private static void DeclararRecursosDaEtapa(ProcessoSeletivo processo, ReferenciaRegra contagem, ReferenciaRegra prazo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        ProdutoDaEtapa primeiro = ProdutoDaEtapa.Criar(PrimeiroTipo, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaEtapa segundo = ProdutoDaEtapa.Criar(SegundoTipo, PapelDaPublicacaoPrevista.Preliminar);

        processo.DefinirAlgoritmoContagemPrazo(contagem).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos(
            [
                primeiro, ProdutoDaEtapa.Criar(PrimeiroTipo, PapelDaPublicacaoPrevista.Definitivo),
                segundo, ProdutoDaEtapa.Criar(SegundoTipo, PapelDaPublicacaoPrevista.Definitivo),
            ]).IsSuccess.Should().BeTrue();
        etapa.DefinirRecursos([Recurso(prazo, primeiro.Id, DiasDoPrimeiro), Recurso(prazo, segundo.Id, DiasDoSegundo)]).IsSuccess.Should().BeTrue();
    }

    private static RecursoDaEtapa Recurso(ReferenciaRegra regra, Guid preliminarId, decimal dias) =>
        RecursoDaEtapa.Criar(
            ReferenciaRegra.De(regra.Codigo, regra.Versao, regra.Hash),
            ParametrosDoRecursoDeTeste.Declarados(dias) with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            preliminarId).Value!;

    private async Task<Guid> PublicarOPreliminarAsync(HttpClient client, Guid processoId, string tipo)
    {
        Guid item = await PreliminarDaEtapaAsync(client, processoId, tipo);
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, processoId, TiposDeMidiaDeArquivo.Pdf, "lista.pdf");
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(client, processoId, item, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());

        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
    }

    private static async Task<Guid> PreliminarDaEtapaAsync(HttpClient client, Guid processoId, string tipo) =>
        (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(client, processoId)).GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("etapas").EnumerateArray())
            .SelectMany(static etapa => etapa.GetProperty("produtos").EnumerateArray())
            .Single(produto => produto.GetProperty("tipoCodigo").GetString() == tipo
                && produto.GetProperty("papel").GetProperty("codigo").GetString() == "PRELIMINAR").GetProperty("id").GetGuid();
}
