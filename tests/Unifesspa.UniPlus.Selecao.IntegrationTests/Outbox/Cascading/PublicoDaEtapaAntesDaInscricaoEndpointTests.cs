namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class PublicoDaEtapaAntesDaInscricaoEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publicar_EtapaDeIsencaoComModalidade_RespeitaMomentoDaInscricao(bool mesmoMomento)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processo, Guid documento) = await SemearAsync(mesmoMomento);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await ApoioDaPublicacaoDoProcessoSeletivo.PostPublicarAsync(
            cliente, processo, documento, ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        await ConferirAsync(resposta, mesmoMomento);
    }

    private async Task<(Guid Processo, Guid Documento)> SemearAsync(bool mesmoMomento)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco,
            new OpcoesDoProcessoSeletivoPublicavel
            {
                Nome = $"Público antes da inscrição {Guid.CreateVersion7()}",
                ComDadosDaInscricao = true,
                OrdemDaFaseDeResultado = 3,
                CodigoDaFaseDaEtapa = "ISENCAO",
                InicioDaFaseDeResultado = new DateTimeOffset(2026, 3, 21, 0, 0, 0, TimeSpan.Zero),
                FimDasInscricoes = new DateTimeOffset(2026, 3, 27, 0, 0, 0, TimeSpan.Zero),
                FasesAdicionais = [FaseDeIsencao(), FaseDeInscricao(mesmoMomento)],
            });
        return (processo.Id, documento.Id);
    }

    private static FaseCronograma FaseDeIsencao()
    {
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "ISENCAO", OrigemDataFase.NoEdital, agrupaEtapas: true,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: true);
        return FaseDoCronogramaPublicavelDeTeste.Criar(origem, 1,
            new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 7, 0, 0, 0, TimeSpan.Zero));
    }

    private static FaseCronograma FaseDeInscricao(bool mesmoMomento)
    {
        OrigemDoTipoDeFase origem = OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false);
        return FaseDoCronogramaPublicavelDeTeste.Criar(origem, 2,
            new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero), mesmoMomento);
    }

    private static async Task ConferirAsync(HttpResponseMessage resposta, bool mesmoMomento)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        if (mesmoMomento)
        {
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, corpo);
            return;
        }

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
            erro.GetProperty("field").GetString() == "/etapas/0/condicaoDoPublico/0/0/codigoDoDado" &&
            erro.GetProperty("code").GetString() == "uniplus.selecao.processo_seletivo.dado_conhecido_em_fase_posterior");
    }
}
