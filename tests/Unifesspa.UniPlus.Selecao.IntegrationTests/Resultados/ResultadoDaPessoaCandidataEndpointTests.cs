namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Resultados;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A pessoa candidata consulta o resultado da classificação pela API, com o edital do PSR e o banco real.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ResultadoDaPessoaCandidataEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Antes da publicação a lista vem vazia, e o que o cálculo diz não muda a resposta nem é lido")]
    public async Task AntesDaPublicacao_RespostaNaoDependeDoCalculo()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: false);
        (HttpStatusCode Status, string? Tipo, byte[] Corpo) semCalculo = await ReceberAsync(cenario);
        ResultadoDaPessoaNoCurso eliminada = new(1, Guid.CreateVersion7(), SituacaoNoCurso.Eliminada, ModalidadeDaVagaCodigo: null);
        cenario.Calculo.ObterAsync(default, default, default, default)
            .ReturnsForAnyArgs(new ResultadoDaPessoaNaClassificacao(Guid.CreateVersion7(), [eliminada], Parecer: null, Sentido: null));

        (HttpStatusCode Status, string? Tipo, byte[] Corpo) comEliminacao = await ReceberAsync(cenario);

        semCalculo.Status.Should().Be(HttpStatusCode.OK);
        semCalculo.Corpo.Should().Equal("[]"u8.ToArray());
        comEliminacao.Status.Should().Be(semCalculo.Status);
        comEliminacao.Tipo.Should().Be(semCalculo.Tipo);
        comEliminacao.Corpo.Should().Equal(semCalculo.Corpo);
        await cenario.Calculo.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default, default);
    }

    [Fact(DisplayName = "Depois do preliminar a pessoa vê a situação e a vaga no curso, quem responde e o prazo de recurso")]
    public async Task DepoisDoPreliminar_ItemComPrazo()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true);
        await cenario.ClassificarAsync();

        JsonElement resultado = (await cenario.LerListaAsync()).EnumerateArray().Should().ContainSingle().Subject;

        resultado.GetProperty("publicacao").GetProperty("atoId").GetGuid().Should().Be(cenario.AtoId);
        resultado.GetProperty("publicacao").GetProperty("papel").GetProperty("codigo").GetString().Should().Be("PRELIMINAR");
        resultado.GetProperty("participou").GetBoolean().Should().BeTrue();
        ConferirVagaNoCurso(resultado);
        resultado.GetProperty("responsavel").GetProperty("unidade").GetProperty("sigla").GetString().Should().Be("CEPS");
        resultado.GetProperty("prazoDeRecurso").GetProperty("prazoDeRecursoId").GetGuid().Should().Be(cenario.PrazoId);
    }

    private static void ConferirVagaNoCurso(JsonElement resultado)
    {
        JsonElement noCurso = resultado.GetProperty("cursos").EnumerateArray().Should().ContainSingle().Subject;
        noCurso.GetProperty("opcao").GetInt32().Should().Be(1);
        noCurso.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CLASSIFICADA");
        noCurso.GetProperty("modalidadeDaVaga").GetProperty("codigo").GetString().Should().NotBeNullOrEmpty();
        noCurso.GetProperty("curso").GetString()
            .Should().Be("Física (Licenciatura) — Instituto de Ciências Exatas — Marabá — Matutino");
    }

    [Fact(DisplayName = "Outra pessoa autenticada não encontra a inscrição, e o resultado dela não é lido")]
    public async Task OutraPessoa_NaoEncontraENadaELido()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true);

        using HttpResponseMessage resposta = await cenario.ListarComoOutraPessoaAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task<(HttpStatusCode Status, string? Tipo, byte[] Corpo)> ReceberAsync(CenarioDosResultadosPeloEndpoint cenario)
    {
        using HttpResponseMessage resposta = await cenario.ListarAsync();

        return (resposta.StatusCode, resposta.Content.Headers.ContentType?.ToString(), await resposta.Content.ReadAsByteArrayAsync());
    }
}
