namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposFase;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposBanca;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CadastroDaImportacaoDasNotasEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact(DisplayName = "Os tipos de fase e banca podem ser cadastrados e consultados")]
    public async Task Criar_TiposDaImportacao_ConsultasRetornamOsCodigos()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        Guid faseId = await ApoioDosEndpointsDeTipoFase.CriarAsync(client, new CorpoDoTipoDeFase
        {
            Codigo = "IMPORTACAO_NOTAS_INEP",
            Nome = "Importação das notas do ENEM",
            Descricao = "Período em que a banca responsável gera o envio ao INEP, importa as respostas e resolve divergências das edições do ENEM previstas no edital.",
        });
        JsonElement fase = await ApoioDosEndpointsDeTipoFase.ObterAsync(client, faseId);
        fase.GetProperty("codigo").GetString().Should().Be("IMPORTACAO_NOTAS_INEP");
        using JsonDocument banca = await CriarBancaAsync(client);
        banca.RootElement.GetProperty("codigo").GetProperty("codigo").GetString().Should().Be("BANCA_AVALIACAO_CLASSIFICACAO");
        banca.RootElement.GetProperty("codigo").GetProperty("rotulo").GetString().Should().Be("Banca avaliadora da classificação");
    }

    private static Task<JsonDocument> CriarBancaAsync(HttpClient client) =>
        ChamadasDeTiposDeBancaDeTeste.CriarELerAsync(client, new
        {
            codigo = "BANCA_AVALIACAO_CLASSIFICACAO",
            nome = "Banca avaliadora da classificação",
            papel = "AVALIA_O_MERITO",
            exigeDuasOuMaisBancas = false,
            encerraRecursoNaPrimeiraInstancia = false,
            tiposDeDecisaoJulgados = new[] { "CLASSIFICACAO" },
        });
}
