namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>A situação da importação e o andamento do cálculo, pelas rotas.</summary>
public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests
{
    [Fact(DisplayName = "Antes da confirmação, a situação diz quem pode confirmar, sem impedimento, e o cálculo impedido pela falta dela")]
    public async Task Consultar_AntesDeConfirmar()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();

        JsonElement antes = await CorpoAsync(await ObterAsync(Rota(cenario)), HttpStatusCode.OK);

        antes.GetProperty("contaPodeConfirmar").GetBoolean().Should().BeTrue();
        antes.GetProperty("confirmacao").ValueKind.Should().Be(JsonValueKind.Null);
        antes.GetProperty("impedimentos").GetArrayLength().Should().Be(0);
        antes.GetProperty("resumo").GetProperty("inscricoes").GetInt32().Should().Be(cenario.Inscricoes.Count);
        CodigoDaSituacao(antes).Should().Be("CALCULO_IMPEDIDO");
    }

    [Fact(DisplayName = "Depois da confirmação e do cálculo, a situação traz a confirmação que vale e o cálculo, sem conta nem resumo")]
    public async Task Consultar_DepoisDeConfirmar()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);
        await AguardarCalculoAsync(cenario);

        JsonElement depois = await CorpoAsync(await ObterAsync(Rota(cenario)), HttpStatusCode.OK);
        JsonElement andamento = await CorpoAsync(await ObterAsync(RotaDoAndamento(cenario)), HttpStatusCode.OK);

        depois.GetProperty("confirmacao").GetProperty("vale").GetBoolean().Should().BeTrue();
        CodigoDaSituacao(depois).Should().Be("CALCULADA");
        depois.GetProperty("calculo").GetProperty("calculoId").GetGuid().Should().Be((await CalculosAsync(cenario)).Single().Id);
        andamento.GetProperty("emAndamento").GetBoolean().Should().BeFalse();
        depois.GetRawText().Should().NotContain("test-user-id").And.NotContain((await GravadasAsync(cenario)).Single().ResumoDasEntradas!);
    }

    [Theory(DisplayName = "O item do resultado só vem a quem pode consultar a classificação; sem a permissão, o campo não existe")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_ProdutoId(bool consultaAClassificacao)
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        string conta = await IntegranteDaBancaAsync(cenario, consultaAClassificacao);

        JsonElement situacao = await CorpoAsync(await ConsultarAsync(_host, Rota(cenario), conta), HttpStatusCode.OK);

        situacao.GetProperty("contaPodeConfirmar").GetBoolean().Should().BeFalse();
        situacao.GetProperty("calculo").TryGetProperty("produtoId", out JsonElement produto).Should().Be(consultaAClassificacao);
        if (consultaAClassificacao) produto.GetGuid().Should().Be(HostComCalculoDeTeste.Resultado.Id);
    }

    [Fact(DisplayName = "Sem permissão, sem designação ou em outra etapa, as duas consultas respondem 404")]
    public async Task Consultar_SemAcesso_NaoEncontrado()
    {
        Publicado publicado = await SemearEPublicarAsync(fixture);
        Cenario cenario = new(publicado, new Dictionary<int, Guid>(), fixture);
        string semDesignacao = await ContaComPermissaoAsync(PermissaoSelecao.LotesDoRetornoDoInepConsultar);
        foreach (string conta in new[] { semDesignacao, Marlene })
        {
            await EsperarNaoEncontradoAsync(await ConsultarAsync(_host, Rota(cenario), conta));
            await EsperarNaoEncontradoAsync(await ConsultarAsync(_host, RotaDoAndamento(cenario), conta));
        }

        Guid outraEtapa = Guid.CreateVersion7();
        await EsperarNaoEncontradoAsync(await ObterAsync(Rota(cenario, outraEtapa)));
        await EsperarNaoEncontradoAsync(await ObterAsync(RotaDoAndamento(cenario, outraEtapa)));
    }

    private async Task<string> IntegranteDaBancaAsync(Cenario cenario, bool consultaAClassificacao)
    {
        string conta = await ContaComPermissaoAsync(PermissaoSelecao.LotesDoRetornoDoInepConsultar);
        await DesignarAsync(fixture, cenario.Processo.ProcessoId, new(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        if (consultaAClassificacao) await ConcederAsync(conta, PermissaoSelecao.ClassificacaoConsultar, UnidadesDeTeste.Cga.OrigemId);
        return conta;
    }

    private static async Task EsperarNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        using (resposta)
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
    }

    // Sem conta nomeada é a presidência: o administrador dos testes, com a concessão que ele ganha na unidade do processo.
    private Task<HttpResponseMessage> ObterAsync(string rota) => EnviarAsync(Requisicao(HttpMethod.Get, rota), chave: null);

    internal static string RotaDoAndamento(Cenario cenario, Guid? etapa = null) => $"{Rota(cenario, etapa)}/andamento-do-calculo";

    private static string? CodigoDaSituacao(JsonElement corpo) =>
        corpo.GetProperty("calculo").GetProperty("situacao").GetProperty("codigo").GetString();
}
