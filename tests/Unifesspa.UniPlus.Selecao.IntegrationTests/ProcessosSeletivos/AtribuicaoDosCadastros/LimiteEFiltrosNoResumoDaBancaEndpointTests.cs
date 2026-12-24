namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class LimiteEFiltrosNoResumoDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string TipoDoResumo = "resumo-dos-cadastros-da-banca";
    private const string TipoDaLista = "cadastro-da-banca";

    [Fact(DisplayName = "Quem está no limite continua vendo que a chamada permite assumir, e o pedido de assumir é recusado pelo limite")]
    public async Task Resumir_PessoaNoLimite_MantemPermiteAssumir()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture, limite: 1);
        await leitura.Cenario.NovoCadastroConvocadoAsync(await leitura.HabilitarAsync());
        Guid disponivel = await leitura.Cenario.NovoCadastroConvocadoAsync();

        JsonElement resumo = await leitura.CorpoAsync(Resumo, TipoDoResumo);

        resumo.GetProperty("minhasEmAnalise").GetInt32().Should().Be(1);
        resumo.GetProperty("chamadas").EnumerateArray().Should().HaveCount(2).And.OnlyContain(static chamada =>
            chamada.GetProperty("permiteAssumir").GetBoolean() && chamada.GetProperty("limite").GetInt32() == 1);
        await ConferirRecusaPeloLimiteAsync(leitura, disponivel);
    }

    [Fact(DisplayName = "Filtrar ou paginar a lista não altera o resumo")]
    public async Task Resumir_DepoisDeListarComFiltroEPagina_DevolveOMesmoResumo()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture, limite: 4);
        DesignacaoNaBanca minha = await leitura.HabilitarAsync();
        await leitura.Cenario.NovoCadastroConvocadoAsync(minha);
        await leitura.Cenario.NovoCadastroConvocadoAsync(minha);
        await leitura.Cenario.NovoCadastroConvocadoAsync();
        JsonElement antes = await leitura.CorpoAsync(Resumo, TipoDoResumo);

        await ConferirListasRestritasAsync(leitura);
        JsonElement depois = await leitura.CorpoAsync(Resumo, TipoDoResumo);

        depois.GetRawText().Should().Be(antes.GetRawText());
        depois.GetProperty("minhasEmAnalise").GetInt32().Should().Be(2);
        depois.GetProperty("chamadas").GetArrayLength().Should().Be(3);
    }

    private static async Task ConferirListasRestritasAsync(LeituraPelaRotaDeTeste leitura)
    {
        await ConferirListaRestritaAsync(leitura, $"{Lista}?limit=1", quantos: 1);
        await ConferirListaRestritaAsync(leitura, $"{Lista}?situacao=DISPONIVEL", quantos: 1);
        await ConferirListaRestritaAsync(leitura, $"{Lista}?modalidade=LB_Q", quantos: 0);
    }

    private static async Task ConferirListaRestritaAsync(LeituraPelaRotaDeTeste leitura, string caminho, int quantos) =>
        (await leitura.CorpoAsync(caminho, TipoDaLista)).GetArrayLength().Should().Be(quantos);

    private static async Task ConferirRecusaPeloLimiteAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        using HttpResponseMessage resposta = await leitura.Pessoa.AssumirAsync(leitura.Pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.avaliacao.limite_atingido");
    }
}
