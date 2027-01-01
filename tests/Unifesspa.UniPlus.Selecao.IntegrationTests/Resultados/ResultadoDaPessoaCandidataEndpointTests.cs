namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Resultados;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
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

    [Fact(DisplayName = "A publicação com cálculo gravado mostra a situação da pessoa")]
    public async Task DepoisDoPreliminar_ComCalculoPublicado_MostraSituacao()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await cenario.GravarCalculoPublicadoAsync();

        JsonElement resultado = (await cenario.LerListaAsync()).EnumerateArray().Should().ContainSingle().Subject;

        resultado.GetProperty("participou").GetBoolean().Should().BeTrue();
        ConferirVagaNoCurso(resultado);
    }

    [Fact(DisplayName = "A leitura do cálculo publicado respeita a inscrição e o processo")]
    public async Task LeituraReal_CalculoPublicado_RespeitaInscricaoEProcesso()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await using CenarioDosResultadosPeloEndpoint outro = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: false, leituraReal: true);
        (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, cenario.InscricaoId)).Should().BeNull();
        await cenario.GravarCalculoPublicadoAsync();

        ResultadoDaPessoaNaClassificacao classificada = (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, cenario.InscricaoId))!;
        ResultadoDaPessoaNaClassificacao eliminada = (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, cenario.InscricoesDoCalculo[^1]))!;
        ResultadoDaPessoaNaClassificacao ausente = (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, outro.InscricaoId))!;

        classificada.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        eliminada.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        ausente.Cursos.Should().BeEmpty();
        ausente.Parecer.Should().BeNull();
        (await cenario.LerCalculoAsync(outro.ProcessoId, cenario.AtoId, cenario.InscricaoId)).Should().BeNull();
    }

    [Fact(DisplayName = "Um cálculo posterior não publicado não altera a situação publicada")]
    public async Task LeituraReal_CalculoPosterior_MantemSituacaoPublicada()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await cenario.GravarCalculoPublicadoAsync();
        await cenario.GravarCalculoPosteriorAsync();

        ResultadoDaPessoaNaClassificacao resultado = (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, cenario.InscricaoId))!;

        resultado.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        resultado.Cursos.Should().ContainSingle().Which.Situacao.Should().Be(SituacaoNoCurso.Classificada);
    }

    [Fact(DisplayName = "A pessoa recebe pela rota o motivo, os itens e o texto do parecer do cálculo ligado ao ato publicado, não o do cálculo mais recente")]
    public async Task Parecer_DoCalculoLigadoAoAto_EhOQueAPessoaRecebe()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await cenario.GravarCalculoPublicadoAsync();
        Guid eliminada = cenario.InscricoesDoCalculo[^1];
        MotivoDeDecisao preliminar = await cenario.GravarParecerDeEliminacaoAsync(eliminada, 1, ["3.8"], "Texto do parecer do preliminar.");
        await cenario.GravarCalculoPosteriorAsync(noCicloSeguinte: true);
        MotivoDeDecisao posterior = await cenario.GravarParecerDeEliminacaoAsync(eliminada, 2, ["9.2"], "Texto do parecer do cálculo mais recente.");

        JsonElement resultado = (await cenario.LerListaDaOutraInscricaoAsync()).EnumerateArray().Should().ContainSingle().Subject;

        posterior.Id.Should().NotBe(preliminar.Id);
        ConferirParecer(resultado.GetProperty("parecer"), preliminar);
    }

    private static void ConferirParecer(JsonElement parecer, MotivoDeDecisao motivo)
    {
        parecer.ValueKind.Should().Be(JsonValueKind.Object);
        parecer.GetProperty("motivo").GetProperty("codigo").GetString().Should().Be(motivo.Codigo.Valor);
        parecer.GetProperty("motivo").GetProperty("nome").GetString().Should().Be(motivo.Descricao);
        parecer.GetProperty("itensDescumpridos").EnumerateArray().Select(static item => item.GetString()).Should().Equal("3.8");
        parecer.GetProperty("texto").GetString().Should().Be("Texto do parecer do preliminar.");
    }

    [Fact(DisplayName = "Preliminar e definitivo mantêm seus próprios cálculos")]
    public async Task LeituraReal_PreliminarEDefinitivo_DevolveCadaSituacao()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await cenario.GravarCalculoPublicadoAsync();
        Guid definitivo = await cenario.PublicarDefinitivoAsync();

        ResultadoDaPessoaNaClassificacao primeira = (await cenario.LerCalculoAsync(cenario.ProcessoId, cenario.AtoId, cenario.InscricaoId))!;
        ResultadoDaPessoaNaClassificacao ultima = (await cenario.LerCalculoAsync(cenario.ProcessoId, definitivo, cenario.InscricaoId))!;

        primeira.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        ultima.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
    }

    [Fact(DisplayName = "O recurso restrito aceita a pessoa eliminada e recusa a classificada")]
    public async Task RecursoRestrito_ComCalculoPublicado_UsaOSentido()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true, leituraReal: true);
        await cenario.GravarCalculoPublicadoAsync();

        (await cenario.ImpedimentoDoRecursoRestritoAsync(cenario.InscricoesDoCalculo[^1])).Should().BeNull();
        (await cenario.ImpedimentoDoRecursoRestritoAsync(cenario.InscricaoId)).Should().Be(RecursoErrorCodes.ResultadoNaoDesfavoravel);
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

    [Fact(DisplayName = "Outra conta não consulta a inscrição nem o cálculo publicado")]
    public async Task OutraConta_ComCalculoPublicado_RecusaSemLerCalculo()
    {
        await using CenarioDosResultadosPeloEndpoint cenario = await CenarioDosResultadosPeloEndpoint.CriarAsync(fixture, comPreliminar: true);
        await cenario.GravarCalculoPublicadoAsync();

        using HttpResponseMessage resposta = await cenario.ListarComoOutraPessoaAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await cenario.Calculo.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default, default);
    }

    private static async Task<(HttpStatusCode Status, string? Tipo, byte[] Corpo)> ReceberAsync(CenarioDosResultadosPeloEndpoint cenario)
    {
        using HttpResponseMessage resposta = await cenario.ListarAsync();

        return (resposta.StatusCode, resposta.Content.Headers.ContentType?.ToString(), await resposta.Content.ReadAsByteArrayAsync());
    }
}
