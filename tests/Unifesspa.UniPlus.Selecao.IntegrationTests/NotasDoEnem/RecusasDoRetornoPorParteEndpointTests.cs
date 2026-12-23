namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class RecusasDoRetornoPorParteEndpointTests(CascadingFixture fixture)
{
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio = new(fixture);
    private readonly ApoioDoRecebimentoDeRetornoDeTeste _registros = new(fixture);
    private const string ParteNaoInformada = "uniplus.selecao.notas_do_enem.parte_do_envio_nao_informada";

    [Fact]
    public async Task Importar_SemEnvioId_RecusaComCampoEnvioId()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, cenario, Formulario(Arquivo(0), numeroDaParte: "1"));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = await LerAsync(resposta);
        ConferirErro(documento.RootElement.GetProperty("errors")[0], ParteNaoInformada, "envioId");
    }

    [Fact]
    public async Task Importar_SemEnvioNemParte_RecusaAmbosEmOrdem()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, cenario, Formulario(Arquivo(0)));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement erros = documento.RootElement.GetProperty("errors");
        erros.GetArrayLength().Should().Be(2);
        ConferirErro(erros[0], ParteNaoInformada, "envioId");
        ConferirErro(erros[1], ParteNaoInformada, "numeroDaParte");
    }

    [Fact]
    public async Task Importar_EnvioInexistente_RecusaComoNaoEncontrado()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, cenario, Formulario(Arquivo(0), envioId: Guid.NewGuid().ToString(), numeroDaParte: "1"));
        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "envio_ao_inep_nao_encontrado");
    }

    [Fact]
    public async Task Importar_ParteInexistente_RecusaComoNaoEncontrada()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, cenario, Formulario(Arquivo(0), envioId: (await cenario.EnvioAsync()).ToString(), numeroDaParte: "2"));
        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "parte_do_envio_nao_encontrada");
    }

    [Fact]
    public async Task Importar_EnvioDeOutraEdicao_RecusaComoNaoEncontrado()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid envio = await cenario.RegistrarEnvioDeOutraEdicaoAsync("2026");
        using MultipartFormDataContent formulario = Formulario(Arquivo(0), envioId: envio.ToString(), numeroDaParte: "1");
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, cenario.Base, formulario);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "envio_ao_inep_nao_encontrado");
    }

    [Fact]
    public async Task Importar_PessoaForaDaParte_RecusaSemGravarOuExporCpf()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(1));
        await ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "retorno_nao_corresponde_a_parte");
        string corpo = await resposta.Content.ReadAsStringAsync();
        foreach (PersonasDeTeste.PessoaFicticia pessoa in Pessoas) corpo.Should().NotContain(pessoa.Cpf);
        (Guid[] Lotes, Guid[] Recebimentos, Guid[] Lancamentos, IReadOnlyList<LancamentoVigente> Notas) registros = await _registros.RegistrosAsync(cenario);
        registros.Lotes.Should().BeEmpty();
        registros.Recebimentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Arquivo de outra parte num envio já substituído traz as duas recusas, com o código da primeira")]
    public async Task Importar_PessoaForaDaParteEEnvioSubstituido_TrazAsDuasRecusas()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        await cenario.EnvioAsync();
        await cenario.GerarOutroEnvioAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(1));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = await LerAsync(resposta);
        documento.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.notas_do_enem.retorno_nao_corresponde_a_parte");
        documento.RootElement.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString()).Should().Equal(
            "uniplus.selecao.notas_do_enem.retorno_nao_corresponde_a_parte", "uniplus.selecao.notas_do_enem.retorno_de_envio_superado");
    }

    [Fact]
    public async Task Importar_SemEnvioEComLeiauteDesconhecido_AcumulaRecusasNaOrdem()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, cenario, Formulario(Arquivo(0), leiaute: "DESCONHECIDO", numeroDaParte: "1"));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement erros = documento.RootElement.GetProperty("errors");
        erros.GetArrayLength().Should().Be(2);
        ConferirErro(erros[0], ParteNaoInformada, "envioId");
        erros[1].GetProperty("code").GetString().Should().Be("uniplus.selecao.notas_do_enem.leiaute_indisponivel");
        documento.RootElement.GetProperty("code").GetString().Should().Be(ParteNaoInformada);
    }

    [Fact]
    public async Task Importar_RetornoParcialComPessoaRepetida_Aceita()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1)]);
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Importar_InscricaoCanceladaDepoisDoEnvio_AceitaELinhaFicaSemInscrito()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        await _apoio.CancelarAposEnvioAsync(cenario, 0);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ImportarAsync(client, cenario, Arquivo(0));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid lote = await IdDoLoteAsync(resposta);
        using HttpRequestMessage consulta = Requisicao(HttpMethod.Get, $"{cenario.Base}/{lote}");
        using HttpResponseMessage detalhe = await client.SendAsync(consulta);
        detalhe.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument documento = await LerAsync(detalhe);
        documento.RootElement.GetProperty("totalDeLinhasSemInscrito").GetInt32().Should().Be(1);
        documento.RootElement.GetProperty("ocorrencias")[0].GetProperty("tipo").GetProperty("codigo").GetString().Should().Be("LINHA_SEM_INSCRITO");
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient client, Cenario cenario, MultipartFormDataContent formulario)
    {
        using (formulario)
        using (HttpRequestMessage pedido = Requisicao(HttpMethod.Post, cenario.Base, formulario))
            return await client.SendAsync(pedido);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be($"uniplus.selecao.notas_do_enem.{codigo}");
    }

    private static void ConferirErro(JsonElement erro, string codigo, string campo)
    {
        erro.GetProperty("code").GetString().Should().Be(codigo);
        erro.GetProperty("field").GetString().Should().Be(campo);
    }
}
