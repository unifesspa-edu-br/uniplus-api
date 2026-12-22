namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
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

    [Fact(DisplayName = "Quem tem a permissão na unidade da fase e está inscrito no processo recebe 403")]
    public async Task InscritoNoProcesso_403()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Caroline, UnidadesDeTeste.Ceps.OrigemId);
        await InscreverAsync(publicado.ProcessoId, Caroline);

        await ConferirAsync(Caroline, publicado.Rota(1), HttpStatusCode.Forbidden);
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
