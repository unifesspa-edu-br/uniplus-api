namespace Unifesspa.UniPlus.Publicacoes.IntegrationTests.TiposAtoPublicado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Publicacoes.IntegrationTests.Infrastructure;

using static TipoAtoPublicadoApoio;

/// <summary>
/// Quem cadastra recebe, na mesma resposta, as recusas do pedido e a vigência sobreposta: a sobreposição
/// só depende do código e da vigência, e é conferida mesmo quando outro campo foi recusado.
/// </summary>
[Collection(PublicacoesEndpointCollection.Name)]
public sealed class TipoAtoPublicadoRecusasJuntasEndpointTests
{
    private const string NomeObrigatorio = "uniplus.publicacoes.tipo_ato.nome_obrigatorio";
    private const string CodigoImutavel = "uniplus.publicacoes.tipo_ato.codigo_imutavel";
    private const string VigenciaSobreposta = "uniplus.publicacoes.tipo_ato.vigencia_sobreposta";

    private readonly PublicacoesEndpointFixture _fixture;
    private readonly TipoAtoPublicadoApoio _apoio;

    public TipoAtoPublicadoRecusasJuntasEndpointTests(PublicacoesEndpointFixture fixture)
    {
        _fixture = fixture;
        _apoio = new TipoAtoPublicadoApoio(fixture);
    }

    [Fact(DisplayName = "POST com nome vazio e vigência sobreposta devolve 422 com as duas recusas, e nada é gravado")]
    public async Task Criar_ComNomeVazioESobreposicao_DevolveAsDuasRecusas()
    {
        string codigo = CodigoUnico();
        await _apoio.CriarAsync(codigo);

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await PostAsync(
            client, new CorpoDoTipoDeAto(codigo) { Nome = "", VigenciaInicio = "2026-06-01" });

        await ConferirRecusasAsync(response, NomeObrigatorio, ("nome", NomeObrigatorio), ("vigenciaInicio", VigenciaSobreposta));
        (await _apoio.ContarPorCodigoAsync(codigo)).Should().Be(1);
    }

    [Fact(DisplayName = "PUT com código diferente e vigência sobreposta devolve 422 com as duas recusas, e o tipo não muda")]
    public async Task Atualizar_ComCodigoDiferenteESobreposicao_DevolveAsDuasRecusas()
    {
        string codigo = CodigoUnico();
        Guid id = await _apoio.CriarAsync(codigo, inicio: "2026-01-01", fim: "2026-03-01");
        await _apoio.CriarAsync(codigo, inicio: "2026-03-01");

        using HttpClient client = _fixture.Factory.CreateClient();
        HttpResponseMessage response = await AtualizarAsync(
            client, id, new CorpoDoTipoDeAto(CodigoUnico()) { Id = id, Nome = "Nome que a recusa não grava", VigenciaInicio = "2026-01-01" });

        await ConferirRecusasAsync(response, CodigoImutavel, ("codigo", CodigoImutavel), ("vigenciaInicio", VigenciaSobreposta));
        using JsonDocument doc = await LerAsync(client, new Uri($"{Base}/{id}", UriKind.Relative));
        doc.RootElement.GetProperty("nome").GetString().Should().Be("Tipo de ato de teste");
    }

    private static async Task ConferirRecusasAsync(
        HttpResponseMessage response, string codigoDaRaiz, params (string Campo, string Codigo)[] esperadas)
    {
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be(codigoDaRaiz);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(erro => (erro.GetProperty("field").GetString()!, erro.GetProperty("code").GetString()!))
            .Should().Equal(esperadas);
    }
}
