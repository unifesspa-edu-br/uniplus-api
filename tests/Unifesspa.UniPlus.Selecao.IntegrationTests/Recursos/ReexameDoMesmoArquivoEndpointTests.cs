namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

/// <summary>O reexame do mesmo arquivo anexado no recurso, com o mesmo conteúdo do que a banca avaliou.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexameDoMesmoArquivoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Reexame_MesmoConteudo_FicaPendenteComOResumoDoArquivoAvaliado()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        Guid arquivo = await cenario.RecorrerAntesDoReexameAsync();
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        string? hashDoAvaliado = await HashAsync(banco, cenario.ArquivoAvaliado);
        string? hashDoReenvio = await HashAsync(banco, arquivo);

        ConferirPendente(await AbrirAsync(cenario), arquivo);

        hashDoAvaliado.Should().NotBeNullOrEmpty();
        hashDoReenvio.Should().Be(hashDoAvaliado);
    }

    private static async Task<JsonElement> AbrirAsync(ResultadoIndeferidoNaAnaliseDeTeste cenario)
    {
        Guid recurso = await cenario.RecursoIdAsync();
        return await cenario.Leitura.CorpoAsync($"{Lista}/{recurso}", "reexame-de-recurso-aberto");
    }

    private static async Task<string?> HashAsync(MonolitoDbContext banco, Guid arquivo) => await banco.ArquivosDaApresentacao
        .AsNoTracking().Where(item => item.Id == arquivo).Select(static item => item.HashSha256).SingleAsync();

    private static void ConferirPendente(JsonElement aberto, Guid arquivo)
    {
        aberto.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("PENDENTE");
        JsonElement item = aberto.GetProperty("itens").EnumerateArray().Should().ContainSingle().Subject;
        item.GetProperty("situacaoDoReexame").GetProperty("codigo").GetString().Should().Be("PENDENTE");
        JsonElement documento = item.GetProperty("arquivos").EnumerateArray().Should().ContainSingle().Subject;
        documento.GetProperty("arquivoId").GetGuid().Should().Be(arquivo);
    }
}
