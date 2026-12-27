namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>A consulta do que impede publicar o resultado pela rota, com o Postgres e a autorização reais.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ImpedimentosDaPublicacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string DaUnidadeDona = "nestor.impedimentos.da.dona";
    private const string SemConcessao = "leandro.impedimentos.sem.concessao";
    private const string CalculoDefasado = "uniplus.selecao.classificacao.calculo_defasado";
    private const string DocumentoNaoGerado = "uniplus.selecao.documento_do_resultado.documento_nao_gerado";

    private readonly WebApplicationFactory<HostAssemblyMarker> _host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public async Task InitializeAsync()
    {
        foreach (string conta in new[] { Marlene, DaUnidadeDona, SemConcessao })
            await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "O documento pronto sem assinados impede a publicação e a resposta não identifica inscrição")]
    public async Task Obter_DocumentoProntoSemAssinados_InformaOImpedimento()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);

        using HttpResponseMessage resposta = await ConsultarAsync(_host, Rota(rotas.ProcessoId));

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonElement impedimentos = await CorpoAsync(resposta, HttpStatusCode.OK);
        impedimentos.GetProperty("exigencia").GetProperty("codigo").GetString().Should().Be("CALCULO_EXIGIDO");
        Documento(impedimentos).Should().Be((documentoId, "PRONTO", true));
        Impedimentos(impedimentos).Should().Equal("uniplus.selecao.documento_do_resultado.sem_arquivo_assinado");
        impedimentos.GetRawText().Should().NotContainAny(rotas.Inscricoes.Select(static id => id.ToString()));
    }

    [Fact(DisplayName = "Sem documento pedido, a resposta traz todos os campos e diz que falta o documento")]
    public async Task Obter_SemDocumento_DizQueFalta()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);

        JsonElement resposta = await ObterAsync(rotas);

        resposta.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            "contaPodeAbrirArquivos", "exigencia", "causas", "calculoId", "documento", "impedimentosDaPrimeiraPublicacao", "conferidoEm");
        resposta.GetProperty("documento").ValueKind.Should().Be(JsonValueKind.Null);
        Impedimentos(resposta).Should().Equal(DocumentoNaoGerado);
    }

    [Fact(DisplayName = "Quando um dado muda depois do cálculo, o impedimento é o cálculo desatualizado, e o documento pronto deixa de ser atual")]
    public async Task Obter_DadoMudou_CalculoEDocumentoDesatualizados()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        await _apoio.RenumerarAsync(rotas.Inscricoes[0], "UNI-99999999");

        JsonElement resposta = await ObterAsync(rotas);

        Impedimentos(resposta).Should().Equal(CalculoDefasado);
        Documento(resposta).Should().Be((documentoId, "PRONTO", false));
        resposta.GetProperty("calculoId").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Fact(DisplayName = "Depois de publicado, a consulta diz o cálculo do ato e responde nulo no que falta para a primeira publicação")]
    public async Task Obter_JaPublicado_ListaNula()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid calculoId = (await ObterAsync(rotas)).GetProperty("calculoId").GetGuid();
        await PublicarAsync(rotas.ProcessoId);
        await _apoio.RenumerarAsync(rotas.Inscricoes[0], "UNI-99999999");

        JsonElement resposta = await ObterAsync(rotas);

        resposta.GetProperty("impedimentosDaPrimeiraPublicacao").ValueKind.Should().Be(JsonValueKind.Null);
        resposta.GetProperty("calculoId").GetGuid().Should().Be(calculoId);
        Documento(resposta).Should().Be((documentoId, "PRONTO", null));
    }

    private async Task PublicarAsync(Guid processoId)
    {
        using HttpClient cliente = _host.CreateClient();
        Guid arquivo = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, processoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        using HttpResponseMessage publicacao = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, processoId, HostComCalculoDeTeste.Resultado.Id, arquivo);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "O dado que muda no meio da consulta não aparece nela, só na seguinte")]
    public async Task Obter_DadoMudaDuranteALeitura_RespondeUmSoInstante()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        int leituras = 0;
        await using WebApplicationFactory<HostAssemblyMarker> comMudanca = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true,
            antesDeGravar: _ => leituras++ == 0 ? _apoio.RenumerarAsync(rotas.Inscricoes[0], "UNI-99999999") : Task.CompletedTask);

        JsonElement durante = await CorpoAsync(await ConsultarAsync(comMudanca, Rota(rotas.ProcessoId)), HttpStatusCode.OK);
        JsonElement depois = await CorpoAsync(await ConsultarAsync(comMudanca, Rota(rotas.ProcessoId)), HttpStatusCode.OK);

        Impedimentos(durante).Should().Equal(DocumentoNaoGerado);
        Impedimentos(depois).Should().Equal(CalculoDefasado);
    }

    [Fact(DisplayName = "A conta só pode abrir os arquivos depois de receber as duas permissões de consultar os dados na unidade da fase")]
    public async Task Obter_PermissoesDosArquivos()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);

        (await PodeAbrirAsync(rotas)).Should().BeFalse();
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DadosIdentificadoresConsultar);
        (await PodeAbrirAsync(rotas)).Should().BeFalse();
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DadosSensiveisConsultar);
        (await PodeAbrirAsync(rotas)).Should().BeTrue();
    }

    [Fact(DisplayName = "O item que não decide a classificação responde 422 com a causa")]
    public async Task Obter_ItemQueNaoDecideAClassificacao_422()
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado publicado = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture);
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, Marlene, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid daHomologacao = (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, publicado.ProcessoId))
            .GetProperty("fases").EnumerateArray().SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())
            .First(static item => item.GetProperty("tipoCodigo").GetString() == HomologacaoDasInscricoesDeTeste.ResultadoDaFase)
            .GetProperty("id").GetGuid();

        JsonElement recusa = await CorpoAsync(
            await ConsultarAsync(fixture.Factory, Rota(publicado.ProcessoId, daHomologacao)), HttpStatusCode.UnprocessableEntity);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.item_sem_decisao_de_classificacao");
    }

    [Fact(DisplayName = "Só a unidade da fase consulta: a dona do processo e quem não tem concessão recebem 404, e quem está inscrito, 403")]
    public async Task Obter_Acesso()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, DaUnidadeDona, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        (await StatusAsync(Rota(rotas.ProcessoId), DaUnidadeDona)).Should().Be(HttpStatusCode.NotFound);
        (await StatusAsync(Rota(rotas.ProcessoId), SemConcessao)).Should().Be(HttpStatusCode.NotFound);
        (await StatusAsync(Rota(rotas.ProcessoId, Guid.CreateVersion7()), Marlene)).Should().Be(HttpStatusCode.NotFound);
        (await StatusAsync(Rota(Guid.CreateVersion7()), Marlene)).Should().Be(HttpStatusCode.NotFound);
        await rotas.InscreverAsync(Marlene);
        (await StatusAsync(Rota(rotas.ProcessoId), Marlene)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Sem autenticação, a consulta responde 401")]
    public async Task Obter_SemAutenticacao_401()
    {
        using HttpClient cliente = _host.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(Rota(Guid.CreateVersion7()), UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static string Rota(Guid processoId, Guid? itemId = null) =>
        $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{itemId ?? HostComCalculoDeTeste.Resultado.Id}/impedimentos-da-publicacao";

    private async Task<JsonElement> ObterAsync(DocumentoPelaRotaDeTeste rotas) =>
        await CorpoAsync(await ConsultarAsync(_host, Rota(rotas.ProcessoId)), HttpStatusCode.OK);

    private async Task<bool> PodeAbrirAsync(DocumentoPelaRotaDeTeste rotas) =>
        (await ObterAsync(rotas)).GetProperty("contaPodeAbrirArquivos").GetBoolean();

    private async Task<HttpStatusCode> StatusAsync(string rota, string conta)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(_host, rota, conta);
        return resposta.StatusCode;
    }

    private static string?[] Impedimentos(JsonElement resposta) => [.. resposta.GetProperty("impedimentosDaPrimeiraPublicacao").EnumerateArray()
        .Select(static causa => causa.GetProperty("codigo").GetString())];

    private static (Guid Id, string? Situacao, bool? Atual) Documento(JsonElement resposta)
    {
        JsonElement documento = resposta.GetProperty("documento");
        return (documento.GetProperty("id").GetGuid(), documento.GetProperty("situacao").GetProperty("codigo").GetString(),
            documento.GetProperty("atual") is { ValueKind: not JsonValueKind.Null } atual ? atual.GetBoolean() : null);
    }
}
