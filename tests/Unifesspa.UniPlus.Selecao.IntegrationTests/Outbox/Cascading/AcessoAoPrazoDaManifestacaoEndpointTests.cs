namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As rotas do prazo decidem o acesso na unidade da fase, antes de ler o corpo, com o ponto de decisão real do host.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AcessoAoPrazoDaManifestacaoEndpointTests(CascadingFixture fixture)
{
    private const string Leandro = "leandro.viana";
    private const string Caroline = "caroline.lima";
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _apoio = new(fixture);

    [Fact(DisplayName = "Sem identificação, as duas rotas respondem 401")]
    public async Task SemToken_401()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();

        await ConferirAsync(null, publicado.Rota(1), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A permissão só na unidade dona do processo responde o mesmo 404 do processo que não existe")]
    public async Task PermissaoSoNaUnidadeDona_404()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Leandro, publicado.UnidadeDona);

        await ConferirAsync(Leandro, publicado.Rota(1), HttpStatusCode.NotFound, NaoEncontrado);
        await ConferirAsync(Leandro, (publicado with { ProcessoId = Guid.CreateVersion7() }).Rota(1), HttpStatusCode.NotFound, NaoEncontrado);
    }

    [Fact(DisplayName = "A permissão na unidade de outra fase do processo não alcança a fase das chamadas")]
    public async Task PermissaoNaUnidadeDeOutraFase_404()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Leandro, UnidadesDeTeste.Cga.OrigemId);

        await ConferirAsync(Leandro, publicado.Rota(1), HttpStatusCode.NotFound, NaoEncontrado);
    }

    [Fact(DisplayName = "Quem tem permissão em outra unidade não reabre o prazo encerrado")]
    public async Task Reabertura_PorOutraUnidade_404()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        await _apoio.ConcederAsync(Caroline, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage primeiro = await _apoio.DefinirAsync(Caroline, publicado.Rota(1), new { inicio = agora.AddDays(-5), fim = agora.AddDays(-1) });
        primeiro.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeiro.Content.ReadAsStringAsync());
        await _apoio.ConcederAsync(Leandro, UnidadesDeTeste.Cga.OrigemId);
        using HttpResponseMessage resposta = await _apoio.DefinirAsync(Leandro, publicado.Rota(1), new { inicio = agora.AddDays(-5), fim = agora.AddDays(2) });
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await ApoioDoPrazoDaManifestacaoNoEndpoint.CodigoAsync(resposta)).Should().Be(NaoEncontrado);
        (await _apoio.GravadosAsync(publicado.ProcessoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem tem a permissão na unidade da fase e está inscrito no processo recebe 403")]
    public async Task InscritoNoProcesso_403()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Caroline, UnidadesDeTeste.Ceps.OrigemId);
        await InscreverAsync(publicado.ProcessoId, Caroline);

        await ConferirAsync(Caroline, publicado.Rota(1), HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Quem só define o prazo o consulta, mas não recebe a lista de quem confirmou")]
    public async Task SoDefinePrazo_ConsultaOPrazoENaoALista()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await DefinirPrazoAsync(publicado);
        await _apoio.ConcederSoAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo);

        await ConferirConsultaAsync(Leandro, publicado.Rota(1), HttpStatusCode.OK);
        await ConferirConsultaAsync(Leandro, publicado.RotaDasManifestacoes(1), HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem só consulta lê o prazo e não o define")]
    public async Task SoConsulta_LeENaoDefine()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await DefinirPrazoAsync(publicado);
        await _apoio.ConcederSoAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.ManifestacoesDeInteresseConsultar);

        await ConferirConsultaAsync(Leandro, publicado.Rota(1), HttpStatusCode.OK);
        using HttpResponseMessage definicao = await _apoio.DefinirAsync(Leandro, publicado.Rota(1), new { inicio = "data inválida" });
        definicao.StatusCode.Should().Be(HttpStatusCode.NotFound, await definicao.Content.ReadAsStringAsync());
    }

    // Define o prazo pela rota; cada teste depois deixa a pessoa só com a permissão que quer provar.
    private async Task DefinirPrazoAsync(ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado)
    {
        await _apoio.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        using HttpResponseMessage resposta = await _apoio.DefinirAsync(
            Leandro, publicado.Rota(1), new { inicio = agora.AddDays(-1), fim = agora.AddDays(5) });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task ConferirConsultaAsync(string contaId, string rota, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(contaId, rota);

        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    private async Task InscreverAsync(Guid processoId, string contaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processoId, DateTimeOffset.UtcNow);
        inscricao.ContaId = contaId;
        inscricao.EmissorToken = TestAuthHandler.DefaultIssuer;
        db.Inscricoes.Add(inscricao);
        await db.SaveChangesAsync();
    }

    // O corpo do pedido é inválido de propósito: a recusa de acesso não pode depender dele.
    private async Task ConferirAsync(string? contaId, string rota, HttpStatusCode esperado, string? codigo = null)
    {
        using HttpResponseMessage definicao = await _apoio.DefinirAsync(contaId, rota, new { inicio = "data inválida" });
        using HttpResponseMessage consulta = await _apoio.ConsultarAsync(contaId, rota);

        foreach (HttpResponseMessage resposta in new[] { definicao, consulta })
        {
            resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
            if (codigo is not null)
            {
                (await ApoioDoPrazoDaManifestacaoNoEndpoint.CodigoAsync(resposta)).Should().Be(codigo);
            }
        }
    }
}
