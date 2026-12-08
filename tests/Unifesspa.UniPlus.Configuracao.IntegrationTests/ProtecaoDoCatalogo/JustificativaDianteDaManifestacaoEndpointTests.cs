namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ProtecaoDoCatalogo;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

/// <summary>
/// A decisão diante de manifestação técnica desfavorável vigente pelo host real (UNI-REQ-0374): aprovar ou recomendar
/// ajuste exige a justificativa, registrada no ato; o administrador do cadastro aceita a recomendação sem nova
/// justificativa.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class JustificativaDianteDaManifestacaoEndpointTests : ManifestacaoDaProtecaoTestBase
{
    private const string Justificativa = "A classificação declarada basta: o documento só comprova a matrícula.";

    public JustificativaDianteDaManifestacaoEndpointTests(ConfiguracaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "Aprovar diante de manifestação desfavorável exige a justificativa, que o ato registra com o indicador")]
    [InlineData("TIPO_DOCUMENTO")]
    [InlineData("DADO_DO_CANDIDATO")]
    public async Task Aprovar_DianteDeDesfavoravel(string cadastro)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, cadastro);
        (await ManifestarAsync(client, Kevin, cadastro, id, "RECOMENDA_NAO_USO")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        HttpResponseMessage semJustificativa = await DecidirComoAsync(client, Betina, cadastro, id, "APROVACAO");
        HttpResponseMessage comJustificativa = await DecidirComoAsync(client, Betina, cadastro, id, "APROVACAO", Justificativa);

        (await CodigoAsync(semJustificativa)).Should().Be("uniplus.configuracao.protecao_do_catalogo.justificativa_exigida_pela_manifestacao");
        comJustificativa.StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonElement ato = await UltimoAtoAsync(client, cadastro, id);
        (ato.GetProperty("ato").GetString(), ato.GetProperty("justificativa").GetString(), ato.GetProperty("dianteDeManifestacaoDesfavoravel").GetBoolean())
            .Should().Be(("APROVACAO", Justificativa, true));
    }

    [Theory(DisplayName = "O ajuste diante de manifestação desfavorável exige a justificativa, e o administrador do cadastro aceita sem nova justificativa")]
    [InlineData("TIPO_DOCUMENTO")]
    [InlineData("DADO_DO_CANDIDATO")]
    public async Task Ajuste_DianteDeDesfavoravel_EAceite(string cadastro)
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid id = await SolicitadoAsync(client, cadastro);
        (await ManifestarAsync(client, Kevin, cadastro, id, "RECOMENDA_AJUSTE")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        HttpResponseMessage semJustificativa = await DecidirComoAsync(client, Betina, cadastro, id, "AJUSTE_RECOMENDADO", recomendada: "SENSIVEL");
        HttpResponseMessage comJustificativa = await DecidirComoAsync(client, Betina, cadastro, id, "AJUSTE_RECOMENDADO", Justificativa, "SENSIVEL");

        (await CodigoAsync(semJustificativa)).Should().Be("uniplus.configuracao.protecao_do_catalogo.justificativa_exigida_pela_manifestacao");
        comJustificativa.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await AceitarAsync(client, cadastro, id)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonElement aprovacao = (await DetalheAsync(client, cadastro, id)).GetProperty("aprovacao");
        (aprovacao.GetProperty("situacao").GetProperty("codigo").GetString(), aprovacao.GetProperty("ciclo").GetInt32()).Should().Be(("APROVADA", 1));
    }

    [Fact(DisplayName = "Sem manifestação, a aprovação aceita a justificativa opcional e o ato a guarda")]
    public async Task Aprovar_SemManifestacao_JustificativaOpcional()
    {
        await PrepararTodosAsync();
        using HttpClient client = Fixture.Factory.CreateClient();
        Guid semJustificativa = await SolicitadoAsync(client, "TIPO_DOCUMENTO");
        Guid comJustificativa = await SolicitadoAsync(client, "TIPO_DOCUMENTO");

        (await DecidirComoAsync(client, Betina, "TIPO_DOCUMENTO", semJustificativa, "APROVACAO")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await DecidirComoAsync(client, Betina, "TIPO_DOCUMENTO", comJustificativa, "APROVACAO", Justificativa)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        JsonElement ato = await UltimoAtoAsync(client, "TIPO_DOCUMENTO", comJustificativa);
        (ato.GetProperty("justificativa").GetString(), ato.GetProperty("dianteDeManifestacaoDesfavoravel").GetBoolean()).Should().Be((Justificativa, false));
    }
}
