namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

/// <summary>Alteração e exclusão da turma de ingresso pelo endpoint, e o que a oferta e a turma inexistentes respondem.</summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AlteracaoEExclusaoDaTurmaDeIngressoEndpointTests
{
    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio;

    public AlteracaoEExclusaoDaTurmaDeIngressoEndpointTests(ConfiguracaoEndpointFixture fixture) => _apoio = new ApoioDosEndpointsDeTurmaDeIngresso(fixture);

    [Fact(DisplayName = "Alterar responde 204 e substitui os seis campos; manter o próprio número e nome é aceito")]
    public async Task Alterar_Valido_204()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());

        using HttpResponseMessage mantendo = await _apoio.AlterarAsync(ofertaId, turmaId, Corpo(vagas: 20));
        using HttpResponseMessage trocando = await _apoio.AlterarAsync(ofertaId, turmaId, Corpo(numero: 5, nome: "Outra", ano: 2028, periodo: 4, vagas: 30, curriculo: "999"));

        mantendo.StatusCode.Should().Be(HttpStatusCode.NoContent);
        trocando.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage lida = await _apoio.ObterAsync(ofertaId, turmaId);
        using JsonDocument turma = JsonDocument.Parse(await lida.Content.ReadAsStringAsync());
        turma.RootElement.GetProperty("numero").GetInt32().Should().Be(5);
        turma.RootElement.GetProperty("anoDeIngresso").GetInt32().Should().Be(2028);
        turma.RootElement.GetProperty("totalDeVagas").GetInt32().Should().Be(30);
        turma.RootElement.GetProperty("identificadorDoCurriculoNoSistemaAcademico").GetString().Should().Be("999");
    }

    [Fact(DisplayName = "Alterar para 16 vagas com outra turma de 15 é 422 e a turma continua com 15")]
    public async Task Alterar_SomaAcima_422ETurmaIntacta()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A", vagas: 15));
        Guid segunda = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B", vagas: 15));

        using HttpResponseMessage resposta = await _apoio.AlterarAsync(ofertaId, segunda, Corpo(numero: 2, nome: "B", vagas: 16));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Should().ContainSingle().Which.Should().Be(("totalDeVagas", Codigo("vagas_do_ano_acima_das_autorizadas")));
        using HttpResponseMessage lida = await _apoio.ObterAsync(ofertaId, segunda);
        using JsonDocument turma = JsonDocument.Parse(await lida.Content.ReadAsStringAsync());
        turma.RootElement.GetProperty("totalDeVagas").GetInt32().Should().Be(15);
    }

    [Fact(DisplayName = "Alterar para o número ou o nome de outra turma do período é 409")]
    public async Task Alterar_NumeroENomeDeOutraTurma_409()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A"));
        Guid segunda = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B"));

        using HttpResponseMessage numero = await _apoio.AlterarAsync(ofertaId, segunda, Corpo(numero: 1, nome: "B"));
        using HttpResponseMessage nome = await _apoio.AlterarAsync(ofertaId, segunda, Corpo(numero: 2, nome: "a"));

        (_, _, (string? Campo, string Codigo)[] porNumero) = await LerRecusaAsync(numero);
        (_, _, (string? Campo, string Codigo)[] porNome) = await LerRecusaAsync(nome);
        numero.StatusCode.Should().Be(HttpStatusCode.Conflict);
        nome.StatusCode.Should().Be(HttpStatusCode.Conflict);
        porNumero.Should().ContainSingle().Which.Should().Be(("numero", Codigo("numero_ja_em_uso_no_ano")));
        porNome.Should().ContainSingle().Which.Should().Be(("nome", Codigo("nome_ja_em_uso_no_periodo")));
    }

    [Fact(DisplayName = "Excluir responde 204, a lista perde a turma e o número e o nome voltam a ficar livres")]
    public async Task Excluir_Existente_204ELibera()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(vagas: 30));

        using HttpResponseMessage exclusao = await _apoio.ExcluirAsync(ofertaId, turmaId);
        Guid nova = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(vagas: 30));

        exclusao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonElement[] turmas = await _apoio.TurmasDaListaAsync(ofertaId);
        turmas.Select(static t => t.GetProperty("id").GetGuid()).Should().Equal(nova);
    }

    [Fact(DisplayName = "Turma de outra oferta é 404 de turma, em consulta, alteração e exclusão")]
    public async Task TurmaDeOutraOferta_404DeTurma()
    {
        Guid ofertaA = await _apoio.CriarOfertaAsync(null);
        Guid ofertaB = await _apoio.CriarOfertaAsync(null);
        Guid turmaDeA = await _apoio.CadastrarComSucessoAsync(ofertaA, Corpo());

        await ConferirNaoEncontradaAsync(await _apoio.ObterAsync(ofertaB, turmaDeA), "turma_de_ingresso");
        await ConferirNaoEncontradaAsync(await _apoio.AlterarAsync(ofertaB, turmaDeA, Corpo(numero: 9, nome: "Outra")), "turma_de_ingresso");
        await ConferirNaoEncontradaAsync(await _apoio.ExcluirAsync(ofertaB, turmaDeA), "turma_de_ingresso");

        (await _apoio.TurmasDaListaAsync(ofertaA)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Depois de excluída a oferta, todas as operações das turmas respondem 404 de oferta")]
    public async Task OfertaExcluida_404DeOferta()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        Guid turmaId = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());
        await ExcluirAOfertaAsync(ofertaId);

        await ConferirNaoEncontradaAsync(await _apoio.ListarAsync(ofertaId), "oferta_curso");
        await ConferirNaoEncontradaAsync(await _apoio.ObterAsync(ofertaId, turmaId), "oferta_curso");
        await ConferirNaoEncontradaAsync(await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 2, nome: "B")), "oferta_curso");
        await ConferirNaoEncontradaAsync(await _apoio.AlterarAsync(ofertaId, turmaId, Corpo()), "oferta_curso");
        await ConferirNaoEncontradaAsync(await _apoio.ExcluirAsync(ofertaId, turmaId), "oferta_curso");
    }

    private static async Task ConferirNaoEncontradaAsync(HttpResponseMessage resposta, string recurso)
    {
        using (resposta)
        {
            (int status, string? codigo, _) = await LerRecusaAsync(resposta);
            status.Should().Be(404);
            codigo.Should().Be($"uniplus.configuracao.{recurso}.nao_encontrada");
        }
    }

    private async Task ExcluirAOfertaAsync(Guid ofertaId)
    {
        using HttpClient client = _apoio.Fixture.Factory.CreateClient();
        using HttpResponseMessage exclusao = await OfertasCurso.ApoioDosEndpointsDeOfertaCurso.EnviarDeleteAdmin(client, ofertaId);
        exclusao.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
