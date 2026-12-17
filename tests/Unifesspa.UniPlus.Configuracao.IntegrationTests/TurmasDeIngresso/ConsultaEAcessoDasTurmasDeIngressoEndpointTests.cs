namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

/// <summary>A consulta pública das turmas de ingresso e a recusa de acesso (401 e 403) que vem antes de qualquer leitura.</summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ConsultaEAcessoDasTurmasDeIngressoEndpointTests : IAsyncLifetime
{
    private const string Marlene = "marlene.martins";

    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio;

    public ConsultaEAcessoDasTurmasDeIngressoEndpointTests(ConfiguracaoEndpointFixture fixture) => _apoio = new ApoioDosEndpointsDeTurmaDeIngresso(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_apoio.Fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A lista é pública, em ordem de ano e número, com _links.self de cada turma")]
    public async Task Listar_SemLogin_200EmOrdem()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        Guid terceira = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "C", ano: 2028));
        Guid segunda = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B"));
        Guid primeira = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A"));

        using HttpResponseMessage resposta = await _apoio.ListarAsync(ofertaId);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType?.MediaType.Should().Be("application/vnd.uniplus.turma-de-ingresso.v1+json");
        using JsonDocument lista = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] turmas = [.. lista.RootElement.EnumerateArray()];
        turmas.Select(static t => t.GetProperty("id").GetGuid()).Should().Equal(primeira, segunda, terceira);
        turmas[0].GetProperty("_links").GetProperty("self").GetString().Should().Be($"/api/configuracao/ofertas-curso/{ofertaId}/turmas/{primeira}");
    }

    [Fact(DisplayName = "Oferta sem turmas devolve lista vazia, e a oferta inexistente devolve 404")]
    public async Task Listar_SemTurmasEOfertaInexistente()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);

        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().BeEmpty();
        using HttpResponseMessage inexistente = await _apoio.ListarAsync(Guid.NewGuid());
        (int status, string? codigo, _) = await LerRecusaAsync(inexistente);
        status.Should().Be(404);
        codigo.Should().Be("uniplus.configuracao.oferta_curso.nao_encontrada");
    }

    [Fact(DisplayName = "A turma por identificador é pública e traz a oferta, os seis campos e _links.self")]
    public async Task Obter_SemLogin_200()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());

        using HttpResponseMessage resposta = await _apoio.ObterAsync(ofertaId, turmaId);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument turma = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        turma.RootElement.GetProperty("id").GetGuid().Should().Be(turmaId);
        turma.RootElement.GetProperty("ofertaCursoId").GetGuid().Should().Be(ofertaId);
        turma.RootElement.GetProperty("totalDeVagas").GetInt32().Should().Be(15);
        turma.RootElement.GetProperty("_links").GetProperty("self").GetString().Should().EndWith($"/turmas/{turmaId}");
    }

    [Fact(DisplayName = "Sem login, cadastrar, alterar e excluir respondem 401")]
    public async Task SemLogin_401NosTresVerbos()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());

        using HttpResponseMessage cadastrar = await _apoio.EnviarSemLoginAsync(HttpMethod.Post, Rota(ofertaId), Corpo(numero: 2, nome: "B"));
        using HttpResponseMessage alterar = await _apoio.EnviarSemLoginAsync(HttpMethod.Put, Rota(ofertaId, turmaId), Corpo());
        using HttpResponseMessage excluir = await _apoio.EnviarSemLoginAsync(HttpMethod.Delete, Rota(ofertaId, turmaId), null);

        new[] { cadastrar, excluir, alterar }.Should().OnlyContain(static r => r.StatusCode == HttpStatusCode.Unauthorized);
        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem não tem a permissão recebe 403 nos três verbos, mesmo com a oferta inexistente")]
    public async Task SemPermissao_403MesmoComOfertaInexistente()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());

        foreach (Guid oferta in new[] { ofertaId, Guid.NewGuid() })
        {
            using HttpResponseMessage cadastrar = await _apoio.CadastrarAsync(oferta, Corpo(numero: 2, nome: "B"), Marlene);
            using HttpResponseMessage alterar = await _apoio.AlterarAsync(oferta, turmaId, Corpo(), Marlene);
            using HttpResponseMessage excluir = await _apoio.ExcluirAsync(oferta, turmaId, Marlene);

            new[] { cadastrar, alterar, excluir }.Should().OnlyContain(static r => r.StatusCode == HttpStatusCode.Forbidden);
        }

        (await _apoio.TurmasDaListaAsync(ofertaId)).Should().ContainSingle();
    }
}
