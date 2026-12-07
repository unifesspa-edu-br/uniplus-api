namespace Unifesspa.UniPlus.Host.IntegrationTests.OfertasCurso;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeOfertaCitadaEmRascunhoTests(MonolitoPostgresFixture fixture)
{
    private const string Rota = "/api/selecao/rascunhos-de-processos-seletivos";
    private const string Conta = "conta_ficticia_oferta_rascunho";
    private const string CodigoDaRecusa = "uniplus.selecao.configuracao_distribuicao_vagas.oferta_curso_nao_encontrada";

    [Fact]
    public async Task Remover_OfertaCitadaEmRascunho_ExcluiEPublicacaoRecusaCodigo()
    {
        (OfertaCurso oferta, string codigo, string unidade) = await SemearCadastrosAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid rascunho = await CriarRascunhoAsync(cliente, unidade, codigo);
        using HttpResponseMessage remocao = await EnviarAsync(cliente, HttpMethod.Delete, $"/api/configuracao/admin/ofertas-curso/{oferta.Id}", administrador: true);
        remocao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Guid documento = await ConfirmarDocumentoDoEditalAsync(rascunho);
        await SemearTipoDeAtoAsync(unidade);
        using HttpResponseMessage publicacao = await PublicarAsync(cliente, rascunho, documento, unidade);
        await ConferirRecusaAsync(publicacao);
        using HttpResponseMessage consulta = await EnviarAsync(cliente, HttpMethod.Get, $"{Rota}/{rascunho}");
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await consulta.Content.ReadAsStringAsync()).Should().Contain(codigo);
    }

    private async Task<(OfertaCurso Oferta, string Codigo, string Unidade)> SemearCadastrosAsync()
    {
        string sufixo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        string codigo = $"OFC_{sufixo}";
        Unidade unidade = CriarUnidade(sufixo);
        Curso curso = Curso.Criar($"CUR_{sufixo}", "Curso de teste", "Bacharelado", "Graduação", null).Value!;
        LocalOferta local = LocalOferta.Criar(new("CAMPUS_SEDE", null, "1504208", "Marabá", "PA", null, null), DateTimeOffset.UtcNow).Value!;
        UnidadeOfertante ofertante = UnidadeOfertante.Criar(Guid.NewGuid(), "FACET", "Faculdade de teste", "Faculdade").Value!;
        OfertaCurso oferta = OfertaCurso.Criar(curso.Id, local.Id, ofertante, new DeclaracaoDaOfertaDeCurso(codigo, "REGULAR", null, "EXTENSIVO", "REGULAR", ["MATUTINO"])).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(unidade, curso, local, oferta);
        await banco.SaveChangesAsync();
        await ConcederPermissoesAsync(unidade.Id);
        return (oferta, codigo, $"U{sufixo}");
    }

    private static Unidade CriarUnidade(string sufixo) => Unidade.Criar(
        "Unidade de teste", new($"unidade-{sufixo.ToLowerInvariant()}", $"U{sufixo}", $"U{sufixo}", null),
        CidadeDaUnidade.Nenhuma, new VigenciaDaUnidade(new DateOnly(2026, 1, 1), null), null, TipoUnidade.Centro, false).Value!;

    private async Task ConcederPermissoesAsync(Guid unidade)
    {
        await ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.OfertasCursoManter);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services,
            PermissaoSelecao.ProcessosConfigurar.Codigo, PermissaoSelecao.ProcessosPublicar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, Conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task SemearTipoDeAtoAsync(string codigo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add((new TipoAtoPublicadoDeTeste { Codigo = codigo, CongelaConfiguracao = true }).Criar().Value!);
        await banco.SaveChangesAsync();
    }

    private static async Task<Guid> CriarRascunhoAsync(HttpClient cliente, string unidade, string codigo)
    {
        string documento = $$"""
            { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
              "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "{{unidade}}" },
              "distribuicaoVagas": [ { "ofertaCursoCodigo": "{{codigo}}", "vagasOfertadasBase": 40,
                "regraDistribuicao": { "codigo": "DISTRIBUICAO_INSTITUCIONAL", "versao": "v1" },
                "modalidades": [ { "codigo": "AC", "quantidadeDeclarada": 40 } ] } ] }
            """;
        using HttpResponseMessage resposta = await EnviarAsync(cliente, HttpMethod.Post, Rota, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return corpo.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<Guid> ConfirmarDocumentoDoEditalAsync(Guid rascunho)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(rascunho, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        await banco.DocumentosAPublicar.AddAsync(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }

    private static Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Guid rascunho, Guid documento, string tipoDeAto) =>
        EnviarAsync(cliente, HttpMethod.Post, $"{Rota}/{rascunho}/publicacao", CorpoDaPublicacao(documento, tipoDeAto), revisao: "\"1\"");

    private static string CorpoDaPublicacao(Guid documento, string tipoDeAto) => JsonSerializer.Serialize(new
    {
        numero = "001/2027",
        documentoEditalId = documento,
        ato = new
        {
            orgao = "CEPS",
            serie = "EDITAL",
            ano = 2027,
            dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow),
            assinante = "Diretor do CEPS",
            tipoAtoCodigo = tipoDeAto,
        },
    });

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, string? corpo = null, bool administrador = false, string? revisao = null)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        AplicarCabecalhos(pedido, administrador, revisao);
        if (corpo is not null)
        {
            pedido.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString());
            pedido.Content = new StringContent(corpo, Encoding.UTF8, "application/json");
        }

        return await cliente.SendAsync(pedido);
    }

    private static void AplicarCabecalhos(HttpRequestMessage pedido, bool administrador, string? revisao)
    {
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        if (administrador)
        {
            pedido.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        }

        if (revisao is not null)
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", revisao);
        }
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
            erro.GetProperty("code").GetString() == CodigoDaRecusa &&
            erro.GetProperty("field").GetString() == "/distribuicaoVagas/0/ofertaCursoCodigo");
    }
}
