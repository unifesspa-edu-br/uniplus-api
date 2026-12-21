namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

/// <summary>
/// A publicação do rascunho pela rota do rascunho: o processo nasce com o identificador do rascunho e a configuração do documento, a
/// versão 1, o ato e a divulgação entram na mesma transação, o rascunho some, e a repetição, a falta de permissão e a revisão
/// obsoleta têm a resposta do contrato.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PublicacaoDoRascunhoEndpointTests : IAsyncLifetime, IAsyncDisposable
{
    private const string Diogo = "diogo.souza";
    private const string Betina = "betina.lima";
    private const string JaPublicado = "uniplus.selecao.rascunho_de_processo_seletivo.ja_publicado";

    private readonly CascadingFixture _fixture;
    private readonly CenarioDaPublicacaoDoRascunho _cenario;

    public PublicacaoDoRascunhoEndpointTests(CascadingFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        _fixture = fixture;
        _cenario = new CenarioDaPublicacaoDoRascunho(fixture);
    }

    public async Task InitializeAsync()
    {
        await _cenario.ConcederConfigurarEPublicarAsync(Diogo, UnidadesDeTeste.Ceps.OrigemId);
        await _cenario.ConcederConfigurarEPublicarAsync(Betina, UnidadesDeTeste.Cga.OrigemId);
    }

    /// <summary>O cenário desta classe, para a conferência de que o fim de cada teste o descarta.</summary>
    internal CenarioDaPublicacaoDoRascunho Cenario => _cenario;

    /// <summary>Descarta o cenário e, com ele, o host que ele criou, para que as conexões dele com o banco fechem.</summary>
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();

    /// <summary>O mesmo descarte, para quem descarta a classe fora do xUnit; descartar duas vezes não tem efeito.</summary>
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact(DisplayName = "Publicar o rascunho completo responde 201 com o endereço do processo e o identificador do rascunho")]
    public async Task Publicar_RascunhoCompleto_201ComLocationECorpo()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.Location!.ToString().Should().EndWith($"/processos-seletivos/{rascunho.Id}");
        (await Corpo(resposta)).GetProperty("id").GetGuid().Should().Be(rascunho.Id);
    }

    [Fact]
    public async Task Publicar_AnexosDefinidos_GravaNomesEOrdemNoAto()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        Guid[] documentos = await SemearAnexosAsync(rascunho.Id);
        using HttpResponseMessage definida = await DefinirAnexosAsync(rascunho.Id, documentos);
        definida.StatusCode.Should().Be(HttpStatusCode.OK);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await NomesDosAnexosAsync(rascunho.Id)).Should().Equal("Segundo.pdf", "Primeiro.pdf");
    }

    private async Task<Guid[]> SemearAnexosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar[] documentos = [.. Enumerable.Range(0, 2).Select(_ =>
            EnviosPendentesDeTeste.Documento(processo, finalidade: FinalidadeDoDocumento.AnexoDoEdital))];
        foreach (DocumentoAPublicar documento in documentos)
            new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        banco.DocumentosAPublicar.AddRange(documentos);
        await banco.SaveChangesAsync();
        return [.. documentos.Select(d => d.Id)];
    }

    private Task<HttpResponseMessage> DefinirAnexosAsync(Guid processo, Guid[] documentos) =>
        new ClienteDoRascunhoDeTeste(_fixture).EnviarAsync(Diogo, HttpMethod.Put,
            $"/api/selecao/processos-seletivos/{processo}/edital/anexos",
            $$"""{"anexos":[{"documentoId":"{{documentos[1]}}","nome":"Segundo"},{"documentoId":"{{documentos[0]}}","nome":"Primeiro"}]}""");

    private async Task<string[]> NomesDosAnexosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AtoDoProcesso ato = await banco.Set<AtoDoProcesso>().AsNoTracking().Include(a => a.Anexos)
            .SingleAsync(a => a.ProcessoSeletivoId == processo);
        return [.. ato.Anexos.OrderBy(a => a.Ordem).Select(a => a.NomeDeExibicao)];
    }

    [Fact(DisplayName = "O sucesso cria processo, versão 1, ato e divulgação na mesma transação e consome o rascunho")]
    public async Task Publicar_CriaTudoEConsomeORascunho()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(Processos: 1, Versoes: 1, Atos: 1, Divulgacoes: 1, Rascunhos: 0));
    }

    [Fact(DisplayName = "O processo publicado tem o nome, as fases e os motivos que o documento do rascunho declara")]
    public async Task Publicar_ProcessoTemAConfiguracaoDoDocumento()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        await _cenario.PublicarAsync(Diogo, rascunho);

        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await banco.ProcessosSeletivos.Include(p => p.CronogramaFases).SingleAsync(p => p.Id == rascunho.Id);

        processo.Identidade.Nome.Should().Be(rascunho.Documento["identificacao"]!["nome"]!.GetValue<string>());
        processo.CronogramaFases.Should().HaveCount(rascunho.Documento["cronograma"]!["fases"]!.AsArray().Count);
        (await banco.MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == rascunho.Id))
            .Should().Be(rascunho.Documento["motivosDeDecisao"]?.AsArray().Count ?? 0);
    }

    [Fact(DisplayName = "Quem só tem permissão em outra unidade e o rascunho inexistente recebem a mesma resposta 404, sem dado do documento")]
    public async Task Publicar_SemPermissaoEInexistente_404()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);

        using HttpResponseMessage semPermissao = await _cenario.PublicarAsync(Betina, rascunho);
        using HttpResponseMessage inexistente = await _cenario.PublicarAsync(Diogo, rascunho with { Id = Guid.CreateVersion7() });

        new[] { semPermissao, inexistente }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NotFound);
        (await semPermissao.Content.ReadAsStringAsync()).Should().NotContain(rascunho.Documento["identificacao"]!["nome"]!.GetValue<string>());
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact(DisplayName = "Sem If-Match a publicação responde 428 e o rascunho continua existindo")]
    public async Task Publicar_SemIfMatch_428()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho, ifMatch: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        (await _cenario.ContarAsync(rascunho.Id)).Rascunhos.Should().Be(1);
    }

    [Fact(DisplayName = "A revisão obsoleta responde 412, nada é criado e o rascunho continua na revisão em que estava")]
    public async Task Publicar_RevisaoObsoleta_412()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho, ifMatch: "\"6\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
        using HttpResponseMessage lido = await _cenario.Cliente.EnviarAsync(Diogo, HttpMethod.Get, $"{Rota}/{rascunho.Id}");
        lido.Headers.ETag!.Tag.Should().Be("\"1\"");
    }

    [Fact(DisplayName = "Repetir a publicação com outra chave de idempotência, como depois de a chave expirar, responde 409 já publicado")]
    public async Task Publicar_Repeticao_409JaPublicado()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        (await _cenario.PublicarAsync(Diogo, rascunho)).StatusCode.Should().Be(HttpStatusCode.Created);

        using HttpResponseMessage repetida = await _cenario.PublicarAsync(Diogo, rascunho);

        repetida.StatusCode.Should().Be(HttpStatusCode.Conflict);
        CodigoDoErro(await Corpo(repetida)).Should().Be(JaPublicado);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(1, 1, 1, 1, 0));
    }

    [Fact(DisplayName = "Duas publicações simultâneas do mesmo rascunho criam um processo, e a outra recebe 409")]
    public async Task Publicar_DuasSimultaneas_UmProcessoEUm409()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        InicioSimultaneoDeTeste inicio = new(2);

        HttpStatusCode[] status = await Task.WhenAll(PublicarJuntoAsync(rascunho, inicio), PublicarJuntoAsync(rascunho, inicio));

        status.Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(1, 1, 1, 1, 0));
    }

    private async Task<HttpStatusCode> PublicarJuntoAsync(RascunhoPronto rascunho, InicioSimultaneoDeTeste inicio)
    {
        await inicio.AguardarOsOutrosAsync();
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        return resposta.StatusCode;
    }

    private static string? CodigoDoErro(JsonElement corpo) => corpo.GetProperty("code").GetString();
}
