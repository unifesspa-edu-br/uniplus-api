namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ConsultaDosConvocadosPelaRotaDeTeste;

/// <summary>Quem não alcança os convocados para a avaliação biopsicossocial, nas três rotas, no host real. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AcessoAosConvocadosDaBiopsicossocialNoHostTests(CascadingFixture fixture)
{
    private const PermissaoSelecao Consultar = PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar;

    [Fact(DisplayName = "A permissão sem designação a banca biopsicossocial responde 404")]
    public async Task SoAPermissao_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(SoAPermissao_404));
        await consulta.ConcederAsync(Consultar);

        await DeveRecusarAsync(consulta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "A designação com a permissão de avaliar, sem a da consulta, responde 404")]
    public async Task SoAvaliar_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(SoAvaliar_404));
        await consulta.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar);
        await consulta.DesignarAsync();

        await DeveRecusarAsync(consulta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem só é de banca de heteroidentificação recebe 404")]
    public async Task SoHeteroidentificacao_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(SoHeteroidentificacao_404), biopsicossocial: false);
        await consulta.HabilitarAsync();

        await DeveRecusarAsync(consulta, HttpStatusCode.NotFound);
    }

    [Theory(DisplayName = "A designação revogada, vencida ou futura responde 404")]
    [InlineData("revogada")]
    [InlineData("vencida")]
    [InlineData("futura")]
    public async Task DesignacaoForaDaVigencia_404(string caso)
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, $"{nameof(DesignacaoForaDaVigencia_404)}_{caso}");
        await consulta.ConcederAsync(Consultar);
        await (caso switch
        {
            "revogada" => consulta.DesignarAsync(revogadaEm: InicioDaDesignacao.AddDays(1)),
            "vencida" => consulta.DesignarAsync(fim: InicioDaDesignacao.AddDays(1)),
            _ => consulta.DesignarAsync(inicio: DateTimeOffset.UtcNow.AddDays(1)),
        });

        await DeveRecusarAsync(consulta, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Quem está inscrito no processo recebe 403, mesmo integrando a banca")]
    public async Task Inscrito_403()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(Inscrito_403));
        await consulta.HabilitarAsync();
        await consulta.InscreverAsync();

        await DeveRecusarAsync(consulta, HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "A chamada futura responde 404 e não aparece entre as chamadas")]
    public async Task ChamadaFutura_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(ChamadaFutura_404));
        await consulta.HabilitarAsync();
        Guid futura = await consulta.ChamadaDeAsync((await consulta.Convocados.ConvocarAsync(1)).Single());
        await consulta.AdiarPublicacaoAsync(futura);

        using HttpResponseMessage chamadas = await consulta.ObterAsync(consulta.RotaDasChamadas);

        (await CorpoAsync(chamadas)).GetProperty("chamadas").GetArrayLength().Should().Be(0);
        await DeveRecusarAChamadaAsync(consulta, futura);
    }

    [Fact(DisplayName = "A chamada de outro processo responde 404")]
    public async Task ChamadaDeOutroProcesso_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(ChamadaDeOutroProcesso_404));
        await consulta.HabilitarAsync();
        ConsultaDosConvocadosPelaRotaDeTeste outro = await CriarAsync(fixture, $"{nameof(ChamadaDeOutroProcesso_404)}_outro");

        await DeveRecusarAChamadaAsync(consulta, await outro.ChamadaDeAsync((await outro.Convocados.ConvocarAsync(1)).Single()));
    }

    [Fact(DisplayName = "Sem autenticação a resposta é 401")]
    public async Task SemAutenticacao_401()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(SemAutenticacao_401));
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(consulta.RotaDasChamadas, UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Sem acesso, o corpo inválido responde a mesma recusa: ele não chega a ser lido")]
    public async Task SemAcesso_CorpoInvalido_404()
    {
        ConsultaDosConvocadosPelaRotaDeTeste consulta = await CriarAsync(fixture, nameof(SemAcesso_CorpoInvalido_404));
        Guid chamada = await consulta.ChamadaDeAsync((await consulta.Convocados.ConvocarAsync(1)).Single());
        using StringContent invalido = new("{", Encoding.UTF8, "application/json");

        using HttpResponseMessage resposta = await consulta.EnviarAsync(HttpMethod.Post, consulta.RotaDaLista(chamada), invalido);

        ConferirRecusa(resposta, HttpStatusCode.NotFound);
    }

    private static async Task DeveRecusarAChamadaAsync(ConsultaDosConvocadosPelaRotaDeTeste consulta, Guid chamada)
    {
        using HttpResponseMessage resumo = await consulta.ObterAsync(consulta.RotaDoResumo(chamada));
        using HttpResponseMessage lista = await consulta.ConsultarAsync(consulta.RotaDaLista(chamada));
        ConferirRecusa(resumo, HttpStatusCode.NotFound);
        ConferirRecusa(lista, HttpStatusCode.NotFound);
    }

    private static async Task DeveRecusarAsync(ConsultaDosConvocadosPelaRotaDeTeste consulta, HttpStatusCode esperado)
    {
        Guid chamada = await consulta.ChamadaDeAsync((await consulta.Convocados.ConvocarAsync(1)).Single());
        foreach (HttpResponseMessage resposta in await consulta.NasTresRotasAsync(chamada))
        {
            using (resposta) ConferirRecusa(resposta, esperado);
        }
    }

    private static void ConferirRecusa(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        resposta.StatusCode.Should().Be(esperado);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }
}
