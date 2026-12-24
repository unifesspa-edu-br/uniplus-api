namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PercursoDaAnaliseDosConvocadosEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Só com o perfil de análise dos convocados e a designação, a pessoa assume, abre o cadastro e o arquivo de cada classe de proteção")]
    public async Task Analisar_ComOPerfilDaInstalacao_AssumeEAbreTudo()
    {
        await using CadastroComCadaClasseDeProtecaoDeTeste cenario = await CadastroComCadaClasseDeProtecaoDeTeste.CriarAsync(fixture);
        LeituraPelaRotaDeTeste leitura = cenario.Leitura;
        await leitura.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados"));
        await leitura.Pessoa.DesignarAsync();
        (Guid cadastro, Guid[] arquivos) = await cenario.NovoDisponivelAsync();

        await AssumirAsync(leitura, cadastro);
        Guid[] mostrados = await ArquivosMostradosAsync(leitura, cadastro);
        await AbrirCadaUmAsync(leitura, cadastro, mostrados);

        mostrados.Should().BeEquivalentTo(arquivos);
        AberturasPermitidas(leitura).Should().BeEquivalentTo(arquivos);
    }

    private static async Task AssumirAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        using HttpResponseMessage resposta = await leitura.Pessoa.AssumirAsync(leitura.Pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<Guid[]> ArquivosMostradosAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        JsonElement aberto = await leitura.CorpoAsync(Cadastro(cadastro), "cadastro-da-banca-aberto");
        return [.. aberto.GetProperty("itens").EnumerateArray()
            .SelectMany(static item => item.GetProperty("arquivos").EnumerateArray())
            .Select(static arquivo => arquivo.GetProperty("arquivoId").GetGuid())];
    }

    private static async Task AbrirCadaUmAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro, Guid[] arquivos)
    {
        foreach (Guid arquivo in arquivos)
        {
            JsonElement acesso = await leitura.CorpoAsync(ArquivosDoCadastroDeTeste.Caminho(cadastro, arquivo), "acesso-arquivo-da-avaliacao");
            acesso.GetProperty("url").GetString().Should().NotBeNullOrEmpty();
        }
    }

    private Guid[] AberturasPermitidas(LeituraPelaRotaDeTeste leitura) =>
        [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(leitura.Pessoa.Conta)
            .Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.DocumentoDaInscricao && registro.Permitido)
            .Select(static registro => registro.ResourceId!.Value)];
}
