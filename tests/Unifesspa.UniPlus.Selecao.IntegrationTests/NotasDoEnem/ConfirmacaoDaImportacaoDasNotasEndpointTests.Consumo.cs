namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.EsperaPeloConsumoDaConfirmacao;

/// <summary>O que o consumo da confirmação faz com o banco real, e o que a publicação do resultado exige dela.</summary>
public sealed partial class ConfirmacaoDaImportacaoDasNotasEndpointTests
{
    [Fact(DisplayName = "A mesma mensagem de confirmação entregue duas vezes grava um cálculo só")]
    public async Task Consumir_MensagemEntregueDuasVezes_GravaUmCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        Guid processo = cenario.Processo.ProcessoId;
        await ConsumindoAsync(_host, processo, () => ConfirmarEExigirNovaAsync(cenario));
        Guid calculo = (await CalculosAsync(cenario)).Should().ContainSingle().Which.Id;

        await ConsumindoAsync(_host, processo, () => EntregarDeNovoAsync(cenario));

        (await CalculosAsync(cenario)).Should().ContainSingle().Which.Id.Should().Be(calculo);
    }

    [Fact(DisplayName = "Com dois servidores na mesma fila, o que não recebeu o pedido calcula, e grava um cálculo só")]
    public async Task Consumir_NoOutroServidor_GravaUmCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        await ConsumidorDe(_host).StopAndDrainAsync();
        await using WebApplicationFactory<HostAssemblyMarker> outro = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);

        await ConsumindoAsync(outro, cenario.Processo.ProcessoId, () => ConfirmarEExigirNovaAsync(cenario));

        CalculoDaClassificacao calculo = (await CalculosAsync(cenario)).Should().ContainSingle().Which;
        calculo.VersaoConfiguracaoId.Should().Be((await GravadasAsync(cenario)).Single().VersaoConfiguracaoId);
        calculo.CalculadoPorConta.Should().Be("test-user-id");
        JsonElement pedido = await CorpoAsync(await PedirAsync(_host, cenario), HttpStatusCode.OK);
        pedido.GetProperty("id").GetGuid().Should().Be(calculo.Id);
    }

    [Theory(DisplayName = "A retificação publicada antes de o consumidor calcular impede o cálculo se reabre as inscrições; se não, ele é da versão nova")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consumir_RetificacaoPublicadaAntesDoCalculo(bool reabreAsInscricoes)
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        await ConsumidorDe(_host).StopAndDrainAsync();
        await ConfirmarEExigirNovaAsync(cenario);
        await (reabreAsInscricoes ? ReabrirAsInscricoesEAguardarOFimAsync(cenario) : RetificarAsync(cenario, inscricoesAte: null));
        (await CalculosAsync(cenario)).Should().BeEmpty();

        await ConsumindoAsync(_host, cenario.Processo.ProcessoId, async () => await ConsumidorDe(_host).StartAsync());

        Guid confirmada = (await GravadasAsync(cenario)).Single().VersaoConfiguracaoId;
        (await CalculosAsync(cenario)).Select(static calculo => calculo.VersaoConfiguracaoId)
            .Should().HaveCount(reabreAsInscricoes ? 0 : 1).And.NotContain(confirmada);
    }

    [Fact(DisplayName = "O resultado definitivo é recusado sem confirmação que valha, e publicado depois de confirmar de novo")]
    public async Task Publicar_Definitivo_ExigeConfirmacaoQueVale()
    {
        Cenario cenario = await _apoio.PrepararComNotasImportadasAsync();
        Guid calculo = await CalcularODefinitivoDepoisDoPreliminarAsync(cenario);
        // As notas são as mesmas: só a confirmação deixa de valer, porque o envio ao INEP e o retorno são posteriores a ela.
        await _apoio.ConsultarOInepDeNovoAsync(cenario);

        JsonElement recusa = await CorpoAsync(
            await PublicarAsync(cenario, HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.UnprocessableEntity);
        await ConsumindoAsync(_host, cenario.Processo.ProcessoId, () => ConfirmarEExigirNovaAsync(cenario));
        Guid ato = (await CorpoAsync(await PublicarAsync(cenario, HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created))
            .GetProperty("atoId").GetGuid();

        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado).And.Contain(NaoConfirmada);
        (await CalculoDoAtoAsync(ato)).Should().Be(calculo);
    }

    private async Task ConfirmarEExigirNovaAsync(Cenario cenario) =>
        await CorpoAsync(await ConfirmarAsync(cenario), HttpStatusCode.Created);

    private async Task EntregarDeNovoAsync(Cenario cenario)
    {
        Guid confirmacao = (await GravadasAsync(cenario)).Single().Id;
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .PublishAsync(new ImportacaoDasNotasConfirmada(cenario.Processo.ProcessoId, confirmacao));
    }

    private async Task<Guid> CalcularODefinitivoDepoisDoPreliminarAsync(Cenario cenario)
    {
        await ConsumindoAsync(_host, cenario.Processo.ProcessoId, () => ConfirmarEExigirNovaAsync(cenario));
        await CorpoAsync(await PublicarAsync(cenario, HostComCalculoDeTeste.Resultado.Id), HttpStatusCode.Created);
        HttpResponseMessage pedido = await PedirAsync(_host, cenario, item: HostComCalculoDeTeste.Definitivo.Id);
        return (await CorpoAsync(pedido, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    private async Task<HttpResponseMessage> PublicarAsync(Cenario cenario, Guid item)
    {
        using HttpClient cliente = _host.CreateClient();
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        return await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId, item, documento);
    }

    private Task<Guid> CalculoDoAtoAsync(Guid ato) => _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.AsNoTracking()
        .Where(publicacao => publicacao.AtoDoProcessoId == ato).Select(static publicacao => publicacao.CalculoId).SingleAsync());
}
