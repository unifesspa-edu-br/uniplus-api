namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class CpfMascaradoDaInscricaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    [Fact]
    public async Task Obter_InscricaoIniciada_DevolveCpfMascarado()
    {
        (Guid processo, _) = await PrepararAsync();
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Get, processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("formulario").GetProperty("respostas").GetProperty("CPF").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
    }

    [Fact]
    public async Task Salvar_MascaraDoCpf_MantemCpfEIndiceEAvancaEtag()
    {
        (Guid processo, Guid inscricao) = await PrepararAsync();
        byte[] indice = await IndiceAsync(inscricao);
        using HttpResponseMessage antes = await EnviarAsync(HttpMethod.Get, processo);
        string etag = antes.Headers.ETag!.Tag;
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, processo, CorpoCpf(PersonasDeTeste.FernandaDrumond.Mascarado), etag);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        string? etagSalvo = json.RootElement.GetProperty("eTag").GetString();
        etagSalvo.Should().NotBeNullOrEmpty().And.NotBe(etag);
        json.RootElement.GetProperty("formulario").GetProperty("respostas").GetProperty("CPF").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        (await RelerAsync(inscricao)).Formulario.Preenchimento.Respostas["CPF"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        (await IndiceAsync(inscricao)).Should().Equal(indice);
    }

    [Fact]
    public async Task Salvar_MascaraDoMembro_MantemCpfNaMesmaOcorrencia()
    {
        (Guid processo, Guid inscricao) = await PrepararAsync(comGrupo: true);
        using HttpResponseMessage inicial = await EnviarAsync(HttpMethod.Get, processo);
        using HttpResponseMessage salvo = await EnviarAsync(HttpMethod.Put, processo, CorpoMembro(PersonasDeTeste.KevinCarvalho.Valor), inicial.Headers.ETag!.Tag);
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
        using JsonDocument jsonSalvo = JsonDocument.Parse(await salvo.Content.ReadAsStringAsync());
        string? etagSalvo = jsonSalvo.RootElement.GetProperty("eTag").GetString();
        etagSalvo.Should().NotBeNullOrEmpty();
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, processo, CorpoMembro(PersonasDeTeste.KevinCarvalho.Mascarado), etagSalvo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("formulario").GetProperty("grupos").GetProperty("COMPOSICAO_FAMILIAR")[0].GetProperty("respostas").GetProperty("CPF_MEMBRO_FAMILIA").GetString().Should().Be(PersonasDeTeste.KevinCarvalho.Mascarado);
        (await RelerAsync(inscricao)).Formulario.Preenchimento.Grupos["COMPOSICAO_FAMILIAR"].Single().Respostas["CPF_MEMBRO_FAMILIA"].GetString().Should().Be(PersonasDeTeste.KevinCarvalho.Valor);
    }

    [Theory]
    [InlineData("***.000.000-**")]
    [InlineData("invalido")]
    public async Task Salvar_CpfInvalido_RecusaNoCampoESemAlteracao(string valor)
    {
        (Guid processo, Guid inscricao) = await PrepararAsync();
        using HttpResponseMessage antes = await EnviarAsync(HttpMethod.Get, processo);
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Put, processo, CorpoCpf(valor), antes.Headers.ETag!.Tag);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument erros = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Erros(erros).Should().Equal(("CPF", "uniplus.selecao.inscricao.resposta_invalida"));
        (await RelerAsync(inscricao)).Formulario.Preenchimento.Respostas["CPF"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        using HttpResponseMessage depois = await EnviarAsync(HttpMethod.Get, processo);
        depois.Headers.ETag!.Tag.Should().Be(antes.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task Salvar_MascaraDivergenteEOutroInvalido_PreservaOrdemDasRecusas()
    {
        (Guid processo, _) = await PrepararAsync();
        using HttpResponseMessage antes = await EnviarAsync(HttpMethod.Get, processo);
        string etag = antes.Headers.ETag!.Tag;
        string Corpo(string cpf) => JsonSerializer.Serialize(new { respostas = new Dictionary<string, object> { ["CPF"] = cpf, ["DATA_NASCIMENTO"] = "1800-01-01" } });
        using HttpResponseMessage mascara = await EnviarAsync(HttpMethod.Put, processo, Corpo("***.000.000-**"), etag);
        mascara.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument errosDaMascara = JsonDocument.Parse(await mascara.Content.ReadAsStringAsync());
        Erros(errosDaMascara).Should().Equal(
            ("CPF", "uniplus.selecao.inscricao.resposta_invalida"),
            ("DATA_NASCIMENTO", "uniplus.selecao.inscricao.data_fora_da_faixa"));
    }

    [Fact]
    public async Task Avaliar_MascaraDoCpf_AplicaExigenciaCondicionadaAoCpfGravado()
    {
        (Guid processo, _) = await PrepararAsync(comRegraDoCpf: true);
        using HttpResponseMessage mascara = await EnviarAsync(HttpMethod.Post, processo, CorpoCpf(PersonasDeTeste.FernandaDrumond.Mascarado), sufixo: "/avaliacoes", recurso: "avaliacao-da-inscricao");
        using HttpResponseMessage divergente = await EnviarAsync(HttpMethod.Post, processo, CorpoCpf("***.000.000-**"), sufixo: "/avaliacoes", recurso: "avaliacao-da-inscricao");
        mascara.StatusCode.Should().Be(HttpStatusCode.OK, await mascara.Content.ReadAsStringAsync());
        divergente.StatusCode.Should().Be(HttpStatusCode.OK, await divergente.Content.ReadAsStringAsync());
        using JsonDocument avaliada = JsonDocument.Parse(await mascara.Content.ReadAsStringAsync());
        using JsonDocument naoRestaurada = JsonDocument.Parse(await divergente.Content.ReadAsStringAsync());
        Documentos(avaliada).Should().Equal(("AUTODECLARACAO_ETNICO_RACIAL", "PENDENTE"));
        Documentos(naoRestaurada).Should().Equal(("AUTODECLARACAO_ETNICO_RACIAL", "PODE_SER_EXIGIDO"));
    }

    [Fact]
    public async Task Enviar_MascaraDoCpf_GravaCpfEDevolveComprovanteSemCpfCompleto()
    {
        (Guid processo, Guid inscricao) = await PrepararAsync();
        using HttpResponseMessage inicial = await EnviarAsync(HttpMethod.Get, processo);
        using JsonDocument json = JsonDocument.Parse(await inicial.Content.ReadAsStringAsync());
        Dictionary<string, object?> respostas = InscricaoPelaBordaDeTeste.RespostasDoEnvio();
        respostas["CPF"] = PersonasDeTeste.FernandaDrumond.Mascarado;
        string corpo = JsonSerializer.Serialize(new { ofertaCursoId = json.RootElement.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(), respostas, grupos = new { }, aceites = Array.Empty<object>() });
        using HttpResponseMessage envio = await EnviarAsync(HttpMethod.Post, processo, corpo, inicial.Headers.ETag!.Tag, "/envio", "recibo-da-inscricao");
        string recibo = await envio.Content.ReadAsStringAsync();
        envio.StatusCode.Should().Be(HttpStatusCode.OK, recibo);
        recibo.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Formatado);
        (await RelerAsync(inscricao)).Formulario.Preenchimento.Respostas["CPF"].GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        using HttpResponseMessage comprovante = await EnviarComprovanteAsync(inscricao);
        comprovante.StatusCode.Should().Be(HttpStatusCode.OK, await comprovante.Content.ReadAsStringAsync());
        (await comprovante.Content.ReadAsStringAsync()).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Formatado);
    }

    private static (string? Campo, string? Codigo)[] Erros(JsonDocument documento) =>
        [.. documento.RootElement.GetProperty("errors").EnumerateArray().Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))];

    private static (string? Tipo, string? Situacao)[] Documentos(JsonDocument documento) =>
        [.. documento.RootElement.GetProperty("documentos").GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("documentos").EnumerateArray())
            .Select(static item => (item.GetProperty("tipoDocumentoCodigo").GetString(), item.GetProperty("situacao").GetProperty("codigo").GetString()))];

    private static string CorpoCpf(string cpf) => JsonSerializer.Serialize(new { respostas = new Dictionary<string, string> { ["CPF"] = cpf } });
    private static string CorpoMembro(string cpf) => JsonSerializer.Serialize(new { grupos = new Dictionary<string, object> { ["COMPOSICAO_FAMILIAR"] = new[] { new { id = "membro-1", respostas = new Dictionary<string, string> { ["CPF_MEMBRO_FAMILIA"] = cpf } } } } });

    private static void ConfigurarGrupo(ProcessoSeletivo processo)
    {
        FatoColetado cpf = FatoColetadoDeTeste.Coletando("CPF_MEMBRO_FAMILIA", 0).ComRotulo("CPF do membro").DeTexto("CPF").ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("IDENTIFICADOR").Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 0).ComRotulo("Família").ComOcorrencias(0, 10).ComObrigatoriedade(Obrigatoriedade.Sempre).ComCampos(cpf).Construir();
        processo.DefinirItens([], grupos: [grupo]).IsSuccess.Should().BeTrue();
    }

    private static void ConfigurarRegraDoCpf(ProcessoSeletivo processo)
    {
        DocumentoExigido exigencia = DocumentoExigido.Criar(
            ChaveLocal.Criar("exigencia_cpf").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(TipoDocumentoSeed.Itens[0].Id, "AUTODECLARACAO_ETNICO_RACIAL", "Autodeclaração étnico-racial", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(processo.CronogramaFases.Single().Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, "CPF", Operador.Igual, JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor)).Value!]),
                new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private async Task<(Guid Processo, Guid Inscricao)> PrepararAsync(bool comGrupo = false, bool comRegraDoCpf = false)
    {
        (Guid processo, _) = await ProcessoPublicadoComExigenciaDeDocumento.PublicarAsync(fixture.Factory, comGrupo ? ConfigurarGrupo : comRegraDoCpf ? ConfigurarRegraDoCpf : null, exigirDocumento: false);
        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Post, processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return (processo, json.RootElement.GetProperty("id").GetGuid());
    }

    private async Task<Inscricao> RelerAsync(Guid id)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IInscricaoRepository>().ObterPorIdAsync(id))!;
    }

    private async Task<byte[]> IndiceAsync(Guid id)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Inscricoes.AsNoTracking().Where(i => i.Id == id).Select(i => i.CpfIndice).SingleAsync();
    }

    private Task<HttpResponseMessage> EnviarComprovanteAsync(Guid id) => EnviarRotaAsync(HttpMethod.Get, $"/api/selecao/inscricoes/{id}/comprovantes/1", null, null, "comprovante-inscricao");
    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, Guid processo, string? corpo = null, string? etag = null, string sufixo = "", string recurso = "inscricao") =>
        EnviarRotaAsync(metodo, $"/api/selecao/processos-seletivos/{processo}/inscricao{sufixo}", corpo, etag, recurso);

    private async Task<HttpResponseMessage> EnviarRotaAsync(HttpMethod metodo, string rota, string? corpo, string? etag, string recurso)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo().ComMunicipio("1504208", "PA", "Marabá").ComCep("68500000", "1504208", "PA")))));
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "cpf-mascarado");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
        if (etag is not null) pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        if (corpo is not null) pedido.Content = new StringContent(corpo, Encoding.UTF8, "application/json");
        return await cliente.SendAsync(pedido);
    }
}
