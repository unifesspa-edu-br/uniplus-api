namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A indicação por análise e o alcance de cada unidade, no host real. A heteroidentificação é da unidade da fase e a entrevista é de outra.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IndicacaoDaBancaNasChamadasNoHostTests(CascadingFixture fixture)
{
    private const string PerfilDaIndicacao = "Indicação da banca dos convocados";
    private readonly string _conta = $"unidade.ficticia.{Guid.NewGuid():N}";

    [Fact(DisplayName = "A análise de outra unidade responde na indicação como a que não existe")]
    public async Task Indicar_AnaliseDeOutraUnidade_IgualAInexistente()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Indicar_AnaliseDeOutraUnidade_IgualAInexistente), UnidadesDeTeste.Cga.OrigemId);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);
        Guid inexistente = Guid.CreateVersion7();

        using HttpResponseMessage indicadaNaOutra = await IndicarAsync(rota, convocados.Entrevista, convocados.Entrevista, pessoa);
        using HttpResponseMessage indicadaSemAnalise = await IndicarAsync(rota, inexistente, convocados.Entrevista, pessoa);

        indicadaNaOutra.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ErrosAsync(indicadaNaOutra)).Should().Be(await ErrosAsync(indicadaSemAnalise));
        (await convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O perfil da indicação, sem a consulta de chamadas, indica")]
    public async Task Indicar_ComOPerfil_SemConsultarChamadas()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(nameof(Indicar_ComOPerfil_SemConsultarChamadas));
        string[] permissoes = PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDaIndicacao);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, _conta, UnidadesDeTeste.Cga.OrigemId, permissoes);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage indicacao = await IndicarAsync(rota, convocados.Bancas[0], convocados.Bancas[0], pessoa);

        permissoes.Should().NotContain("ingresso:chamadas:consultar");
        indicacao.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private async Task<ConvocadosParaAsBancasDeTeste> PrepararAsync(
        string nome, Guid? unidadeDaPermissao = null)
    {
        ConvocadosParaAsBancasDeTeste convocados = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, entrevistaDeOutraUnidade: true);
        foreach (Guid banca in convocados.Bancas) await convocados.DesignarAsync(banca);
        if (unidadeDaPermissao is { } unidade) await ConcederAsync(unidade);
        return convocados;
    }

    private Task<Guid> ConcederAsync(Guid unidadeId) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, _conta, unidadeId, "selecao:bancas:indicar");

    private Task<HttpResponseMessage> IndicarAsync(string rotaDaChamada, Guid analiseId, Guid bancaId, EnvioAConferir pessoa) =>
        EnviarAsync(HttpMethod.Post, $"{rotaDaChamada}/indicacoes-de-banca",
            new { analiseId, bancaId, convocacaoIds = new[] { pessoa.ConvocacaoId } });

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object corpo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Content = JsonContent.Create(corpo);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, _conta);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<string> ErrosAsync(HttpResponseMessage recusada) => (await CorpoAsync(recusada)).GetProperty("errors").GetRawText();

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
