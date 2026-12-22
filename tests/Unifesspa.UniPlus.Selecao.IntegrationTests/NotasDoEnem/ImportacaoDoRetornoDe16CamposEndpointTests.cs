namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>A importação, pela API, do retorno do INEP com 16 campos por linha.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ImportacaoDoRetornoDe16CamposEndpointTests
{
    private static readonly string[] NotasSemMatematica = ["611.1", "722.2", "833.3", "0", "960"];
    private static readonly string[] SituacoesSemMatematica = ["7", "7", "7", "6", "7"];

    private readonly CascadingFixture _fixture;
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio;

    public ImportacaoDoRetornoDe16CamposEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaImportacaoDeNotasDeTeste(fixture);
    }

    [Fact(DisplayName = "na mesma edição, o arquivo de 16 campos grava as mesmas notas e situações que o de 20")]
    public async Task Importar_UmArquivoEmCadaFormato_GravaAsMesmasNotas()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = _fixture.Factory.CreateClient();

        Guid de20 = await ImportarComSucessoAsync(client, cenario, "v1",
            Linha(Pessoas[0], 1, NotasSemMatematica, SituacoesSemMatematica));
        Guid de16 = await ImportarComSucessoAsync(client, cenario, "v2",
            LinhaDe16Campos(Pessoas[1], 2, NotasSemMatematica, SituacoesSemMatematica));

        (await NotasVigentesAsync(cenario, 1)).Should().HaveCount(5).And.BeEquivalentTo(await NotasVigentesAsync(cenario, 0));
        (await DetalheAsync(client, cenario, de20)).GetProperty("leiauteVersao").GetString().Should().Be("v1");
        (await DetalheAsync(client, cenario, de16)).GetProperty("leiauteVersao").GetString().Should().Be("v2");
    }

    [Theory(DisplayName = "o arquivo com a quantidade de campos do outro formato é recusado e nenhuma nota é gravada")]
    [InlineData("v1", 16, 20)]
    [InlineData("v2", 20, 16)]
    public async Task Importar_FormatoTrocado_Recusa(string versao, int camposDoArquivo, int camposEsperados)
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = _fixture.Factory.CreateClient();
        string linha = camposDoArquivo == 16 ? LinhaDe16Campos(Pessoas[0], 1) : Linha(Pessoas[0], 1);

        using HttpResponseMessage resposta = await ImportarNoFormatoAsync(client, cenario, versao, linha);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.arquivo_fora_do_leiaute");
        (await resposta.Content.ReadAsStringAsync()).Should()
            .Contain($"o arquivo tem {camposDoArquivo} campos e o leiaute escolhido espera {camposEsperados}");
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(0);
        (await NotasVigentesAsync(cenario, 0)).Should().BeEmpty();
    }

    [Fact(DisplayName = "no arquivo de 16 campos, a linha sem inscrição aparece com o sexo não informado")]
    public async Task Importar_LinhaSemInscricao_SexoNaoInformado()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        await _apoio.CancelarAposEnvioAsync(cenario, 1);
        using HttpClient client = _fixture.Factory.CreateClient();

        Guid lote = await ImportarComSucessoAsync(client, cenario, "v2",
            LinhaDe16Campos(Pessoas[0], 1), LinhaDe16Campos(Pessoas[1], 2));

        JsonElement ocorrencia = (await DetalheAsync(client, cenario, lote)).GetProperty("ocorrencias")
            .EnumerateArray().Should().ContainSingle().Subject;
        ocorrencia.GetProperty("tipo").GetProperty("codigo").GetString().Should().Be("LINHA_SEM_INSCRITO");
        ocorrencia.GetProperty("sexo").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task<HttpResponseMessage> ImportarNoFormatoAsync(
        HttpClient client, Cenario cenario, string versao, params string[] linhas)
    {
        using MultipartFormDataContent formulario = Formulario(
            Bytes(linhas), versao: versao, envioId: (await cenario.EnvioAsync()).ToString(), numeroDaParte: "1");
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Post, cenario.Base, formulario);
        return await client.SendAsync(requisicao);
    }

    private static async Task<Guid> ImportarComSucessoAsync(
        HttpClient client, Cenario cenario, string versao, params string[] linhas)
    {
        using HttpResponseMessage resposta = await ImportarNoFormatoAsync(client, cenario, versao, linhas);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return await IdDoLoteAsync(resposta);
    }

    private static async Task<JsonElement> DetalheAsync(HttpClient client, Cenario cenario, Guid lote)
    {
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Get, $"{cenario.Base}/{lote}");
        using HttpResponseMessage resposta = await client.SendAsync(requisicao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = await LerAsync(resposta);
        return documento.RootElement.Clone();
    }

    private async Task<IReadOnlyList<(string Area, decimal Nota, SituacaoDaProvaNoEnem Situacao)>> NotasVigentesAsync(
        Cenario cenario, int pessoa)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        ILancamentosDeNotaReader leitor = escopo.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>();
        IReadOnlyList<LancamentoVigente> vigentes = await leitor.ListarVigentesAsync(
            cenario.Processo.EtapaDoEnemId, [cenario.Inscricoes[pessoa]]);
        return [.. vigentes.Select(static l => (l.ItemCodigo, l.Nota, l.Situacao))];
    }
}
