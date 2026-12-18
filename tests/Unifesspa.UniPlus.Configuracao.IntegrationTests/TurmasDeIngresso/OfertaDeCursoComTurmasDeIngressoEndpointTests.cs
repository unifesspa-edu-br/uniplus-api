namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

/// <summary>O identificador do curso no sistema acadêmico e a conferência das vagas anuais contra as turmas, na criação e na alteração da oferta.</summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class OfertaDeCursoComTurmasDeIngressoEndpointTests
{
    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio;

    public OfertaDeCursoComTurmasDeIngressoEndpointTests(ConfiguracaoEndpointFixture fixture) => _apoio = new ApoioDosEndpointsDeTurmaDeIngresso(fixture);

    private async Task<HttpResponseMessage> AlterarOfertaAsync(Guid ofertaId, int? vagasAnuais, string? codigo = null, string? identificador = "2876500")
    {
        Dictionary<string, object?> corpo = ApoioDosEndpointsDeOfertaCurso.CorpoDeAtualizacao(ofertaId, codigo ?? ApoioDosEndpointsDeOfertaCurso.NovoCodigoDaOferta());
        corpo["vagasAnuaisAutorizadas"] = vagasAnuais;
        corpo["identificadorDoCursoNoSistemaAcademico"] = identificador;
        using HttpClient client = _apoio.Fixture.Factory.CreateClient();

        return await ApoioDosEndpointsDeOfertaCurso.EnviarPutAdmin(client, ofertaId, corpo);
    }

    private async Task<Guid> OfertaComDuasTurmasDe15Async()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A", vagas: 15));
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B", vagas: 15));

        return ofertaId;
    }

    [Fact(DisplayName = "O identificador do curso é gravado na criação, trocado na alteração e lido de volta")]
    public async Task Identificador_CriarAlterarLer()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30, ("identificadorDoCursoNoSistemaAcademico", "2876500"));
        using HttpClient client = _apoio.Fixture.Factory.CreateClient();

        using JsonDocument criada = await ApoioDosEndpointsDeOfertaCurso.LerOfertaAsync(client, ofertaId);
        using HttpResponseMessage alteracao = await AlterarOfertaAsync(ofertaId, 30, identificador: "1234567");
        using JsonDocument alterada = await ApoioDosEndpointsDeOfertaCurso.LerOfertaAsync(client, ofertaId);

        criada.RootElement.GetProperty("identificadorDoCursoNoSistemaAcademico").GetString().Should().Be("2876500");
        alteracao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        alterada.RootElement.GetProperty("identificadorDoCursoNoSistemaAcademico").GetString().Should().Be("1234567");
    }

    [Fact(DisplayName = "Identificador do curso com mais de 50 caracteres é 422 na criação")]
    public async Task Identificador_LongoDemaisNaCriacao_422()
    {
        ApoioDosEndpointsDeOfertaCurso.DependenciasDaOferta dependencias = await new ApoioDosEndpointsDeOfertaCurso(_apoio.Fixture).SemearDependenciasAsync("turmas");
        Dictionary<string, object?> corpo = ApoioDosEndpointsDeOfertaCurso.CorpoOferta(dependencias);
        corpo["identificadorDoCursoNoSistemaAcademico"] = new string('9', 51);
        using HttpClient client = _apoio.Fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await ApoioDosEndpointsDeOfertaCurso.EnviarPostAdmin(client, corpo);

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Should().ContainSingle().Which.Should().Be(("identificadorDoCursoNoSistemaAcademico", "uniplus.configuracao.oferta_curso.identificador_do_curso_tamanho"));
    }

    [Fact(DisplayName = "Identificador do curso com mais de 50 caracteres é 422 na alteração")]
    public async Task Identificador_LongoDemais_422()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);

        using HttpResponseMessage alteracao = await AlterarOfertaAsync(ofertaId, 30, identificador: new string('9', 51));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(alteracao);
        status.Should().Be(422);
        erros.Should().ContainSingle().Which.Should().Be(("identificadorDoCursoNoSistemaAcademico", "uniplus.configuracao.oferta_curso.identificador_do_curso_tamanho"));
    }

    [Fact(DisplayName = "Baixar as vagas anuais para 29 com duas turmas de 15 é 422 em vagasAnuaisAutorizadas")]
    public async Task VagasAnuais_AbaixoDaSoma_422()
    {
        Guid ofertaId = await OfertaComDuasTurmasDe15Async();

        using HttpResponseMessage resposta = await AlterarOfertaAsync(ofertaId, 29);

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Should().ContainSingle().Which.Should().Be(("vagasAnuaisAutorizadas", "uniplus.configuracao.oferta_curso.vagas_anuais_abaixo_das_turmas"));
    }

    [Theory(DisplayName = "Vagas anuais iguais à soma ou sem limite são aceitas na alteração da oferta")]
    [InlineData(30)]
    [InlineData(null)]
    public async Task VagasAnuais_NaoAbaixoDaSoma_204(int? vagasAnuais)
    {
        Guid ofertaId = await OfertaComDuasTurmasDe15Async();

        using HttpResponseMessage resposta = await AlterarOfertaAsync(ofertaId, vagasAnuais);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Campo inválido, vagas abaixo da soma e código repetido voltam juntos, nessa ordem")]
    public async Task OrdemDasRecusas_CampoVagasECodigoEmUso()
    {
        Guid ofertaId = await OfertaComDuasTurmasDe15Async();
        string codigoDeOutra = ApoioDosEndpointsDeOfertaCurso.NovoCodigoDaOferta();
        await _apoio.CriarOfertaAsync(30, ("codigo", codigoDeOutra));

        using HttpResponseMessage resposta = await AlterarOfertaAsync(ofertaId, 29, codigoDeOutra, new string('9', 51));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Select(static e => e.Campo).Should().Equal("identificadorDoCursoNoSistemaAcademico", "vagasAnuaisAutorizadas", "codigo");
    }
}
