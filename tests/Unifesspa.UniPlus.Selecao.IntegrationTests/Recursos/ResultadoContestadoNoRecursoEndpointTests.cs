namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>O resultado que o recurso contesta, como a banca o recebe pela API, lido do que está gravado no banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoContestadoNoRecursoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "No recurso contra a classificação, a banca recebe o curso e o parecer do cálculo publicado, sem quem calculou ou avaliou")]
    public async Task Conteudo_ClassificacaoPublicada_TrazCursoEParecer()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        JulgamentoDeRecurso julgamento = await RecorrerDoResultadoDoItemAsync(cenario);
        CalculoContestado calculo = await CalculoContestadoDeTeste.PublicarAsync(fixture.Factory.Services, cenario, julgamento);
        // O edital do cenário não é pelo ENEM, e o cálculo de teste é: a API lê a versão como a de um processo pelo ENEM.
        await using WebApplicationFactory<HostAssemblyMarker> peloEnem = HostDaConsultaDosPareceresDeTeste.Criar(fixture);
        string rota = $"{cenario.Rota[..cenario.Rota.LastIndexOf('/')]}/{julgamento.Id}/conteudo";

        (string corpo, JsonElement contestado) = await LerContestadoAsync(
            cenario.EnviarAsync(HttpMethod.Get, rota, cenario.Integrante, api: peloEnem));

        ConferirParecerDaClassificacao(contestado, calculo.Motivo);
        corpo.Should().NotContain("Servidora de Teste").And.NotContain("Avaliadora de Teste").And.NotContain("conta-ficticia")
            .And.NotContainAny(calculo.Outras.Select(static inscricao => inscricao.ToString()));
    }

    [Fact(DisplayName = "No recurso contra uma chamada, a banca recebe cada documento avaliado, e o que já não consta vem só com o resultado")]
    public async Task Conteudo_Chamada_TrazOsDocumentos()
    {
        await using ChamadaContestadaDeTeste cenario = await ChamadaContestadaDeTeste.CriarAsync(fixture);

        (string corpo, JsonElement contestado) = await LerContestadoAsync(cenario.ConsultarAsync());

        Codigo(contestado, "situacao").Should().Be("PARECER");
        Codigo(contestado, "resultado").Should().Be("INDEFERIDA");
        JsonElement[] documentos = [.. contestado.GetProperty("documentos").EnumerateArray()];
        documentos.Select(static documento => documento.GetProperty("exigencia").GetProperty("id").GetGuid())
            .Should().Equal(cenario.Laudo.Id, cenario.Registro.Id);
        ConferirDocumentoAberto(documentos[0], cenario);
        ConferirDocumentoSoComOResultado(documentos[1]);
        corpo.Should().NotContain(ChamadaContestadaDeTeste.TextoDoRegistro).And.NotContain(cenario.ContaDeQuemAvaliou);
    }

    private Task<JulgamentoDeRecurso> RecorrerDoResultadoDoItemAsync(CenarioDaVotacaoPelaApi cenario) =>
        JulgamentoComRecursoNoBanco.GravarSobreOResultadoDoItemAsync(fixture.Factory.Services, cenario.Processo,
            PersonasDeTeste.KevinCarvalho, DateTimeOffset.UtcNow.AddHours(-1), cenario.Banca.BancaId);

    private static async Task<(string Corpo, JsonElement Contestado)> LerContestadoAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument consulta = JsonDocument.Parse(corpo);
        return (corpo, consulta.RootElement.GetProperty("resultadoContestado").Clone());
    }

    private static void ConferirParecerDaClassificacao(JsonElement contestado, MotivoDeDecisao motivo)
    {
        Codigo(contestado, "situacao").Should().Be("PARECER");
        Codigo(contestado, "motivo").Should().Be(motivo.Codigo.Valor);
        contestado.GetProperty("justificativa").GetString().Should().Be(CalculoContestadoDeTeste.Justificativa);
        contestado.GetProperty("itensDoEdital").EnumerateArray().Select(static item => item.GetString())
            .Should().Equal(CalculoContestadoDeTeste.ItemDescumprido);
        contestado.GetProperty("documentos").GetArrayLength().Should().Be(0);
        JsonElement curso = contestado.GetProperty("cursos").EnumerateArray().Should().ContainSingle().Subject;
        curso.GetProperty("eliminada").GetBoolean().Should().BeTrue();
        curso.GetProperty("causas").EnumerateArray().Select(static causa => causa.GetProperty("edicao").GetString())
            .Should().Equal("2024", "2025");
    }

    private static void ConferirDocumentoAberto(JsonElement laudo, ChamadaContestadaDeTeste cenario)
    {
        Codigo(laudo, "resultado").Should().Be("NAO_ACEITO");
        Codigo(laudo, "motivo").Should().Be(cenario.Motivo.Codigo.Valor);
        laudo.GetProperty("justificativa").GetString().Should().Be(ChamadaContestadaDeTeste.TextoDoLaudo);
        laudo.GetProperty("mudouDepoisDaDecisao").GetBoolean().Should().BeFalse();
        laudo.GetProperty("arquivos").EnumerateArray().Select(static arquivo => arquivo.GetProperty("arquivoId").GetGuid())
            .Should().Equal(cenario.Cadastro.Arquivos.Select(static arquivo => arquivo.Id));
    }

    private static void ConferirDocumentoSoComOResultado(JsonElement registro)
    {
        Codigo(registro, "resultado").Should().Be("NAO_ACEITO");
        registro.TryGetProperty("motivo", out _).Should().BeFalse();
        registro.TryGetProperty("justificativa", out _).Should().BeFalse();
        registro.GetProperty("mudouDepoisDaDecisao").GetBoolean().Should().BeTrue();
        registro.GetProperty("arquivos").GetArrayLength().Should().Be(0);
    }

    private static string? Codigo(JsonElement objeto, string campo) => objeto.GetProperty(campo).GetProperty("codigo").GetString();
}
