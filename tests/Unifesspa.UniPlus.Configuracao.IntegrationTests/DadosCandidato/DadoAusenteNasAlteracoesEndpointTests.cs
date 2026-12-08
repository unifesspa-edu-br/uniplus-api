namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DadoAusenteNasAlteracoesEndpointTests(ConfiguracaoEndpointFixture fixture) : DadoCandidatoAdminEndpointTestBase(fixture)
{
    [Fact]
    public async Task Descritivo_DadoAusente_RetornaRecusaEInexistencia() =>
        await ConferirRecusasAsync("", new { nome = "", descricao = "Descrição" }, "nome", "uniplus.configuracao.dado_candidato.nome_obrigatorio");

    [Fact]
    public async Task Definicao_DadoAusente_RetornaRecusaEInexistencia() =>
        await ConferirRecusasAsync("/definicao", new { pontoResolucao = "INSCRICAO", dominio = "INVALIDO", classificacaoProtecao = "PESSOAL", finalidadeTratamento = "Finalidade", hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL" },
            "dominio", "uniplus.configuracao.dado_candidato.dominio_invalido");

    [Fact]
    public async Task Definicao_DadoAusenteEPontoInvalido_RetornaRecusaEInexistencia() =>
        await ConferirRecusasAsync("/definicao", new { pontoResolucao = "FASE_INEXISTENTE", classificacaoProtecao = "PESSOAL", finalidadeTratamento = "Finalidade", hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL" },
            "pontoResolucao", "uniplus.configuracao.dado_candidato.ponto_resolucao_invalido");

    [Fact]
    public async Task Correcao_DadoAusente_RetornaRecusaEInexistencia() =>
        await ConferirRecusasAsync("/valores/A", new { descricao = new string('x', DadoValorDominio.DescricaoMaxLength + 1) },
            "descricao", "uniplus.configuracao.dado_valor_dominio.descricao_tamanho");

    private async Task ConferirRecusasAsync(string sufixo, object corpo, string campo, string codigo)
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Put, $"{Base}/{Guid.NewGuid()}{sufixo}", corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be(codigo);
        JsonElement[] erros = [.. problema.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Should().HaveCount(2);
        erros[0].GetProperty("field").GetString().Should().Be(campo);
        erros[0].GetProperty("code").GetString().Should().Be(codigo);
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
        erros[1].GetProperty("code").GetString().Should().Be("uniplus.configuracao.dado_candidato.nao_encontrado");
    }
}
