namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>O envio do formulário da convocação pede o encaminhamento às bancas na mesma transação. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncaminhamentoNoEnvioDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Quem envia vai a uma banca, e o reenvio não o tira dela")]
    public async Task Enviar_BancaPronta_EncaminhaEMantemNoReenvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_BancaPronta_EncaminhaEMantemNoReenvio));
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, candidata.Processo);
        foreach (Guid banca in bancas.Bancas) await bancas.DesignarAsync(banca);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);

        (_, string etag) = await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        EncaminhamentoDaConvocacao primeiro = (await bancas.AguardarEncaminhamentosAsync(convocacao)).Single();
        await EnviarAceitoAsync(candidata, convocacao, etag);
        await bancas.EncaminharAsync(new EnvioAConferir(candidata.Processo.Id, candidata.InscricaoId, convocacao));

        primeiro.BancaId.Should().Be(bancas.Bancas[0]);
        (await bancas.EncaminhamentosAsync(convocacao)).Should().ContainSingle().Which.Id.Should().Be(primeiro.Id);
    }

    [Fact(DisplayName = "O rascunho e o envio recusado não pedem nada; o envio repetido com a mesma chave pede uma vez")]
    public async Task Enviar_RascunhoRecusaEChaveRepetida_PedeUmaVez()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_RascunhoRecusaEChaveRepetida_PedeUmaVez));
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        PedidoDeEncaminhamentoNaConfirmacao confirmacoes = new(convocacao);
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComInterceptador(confirmacoes);
        using HttpClient cliente = host.CreateClient();
        await SalvarRascunhoETerEnvioRecusadoAsync(candidata, convocacao, cliente);
        confirmacoes.MensagensVistas.Should().Be(0);

        string etag = await ETagAsync(candidata, convocacao);
        string chave = Guid.CreateVersion7().ToString("D");
        await EnviarPorAsync(candidata, convocacao, cliente, HttpStatusCode.OK, etag, chave);
        await EnviarPorAsync(candidata, convocacao, cliente, HttpStatusCode.OK, etag, chave);

        confirmacoes.MensagensVistas.Should().Be(1);
    }

    [Fact(DisplayName = "Se a transação do envio não se confirma, não ficam o envio nem o pedido")]
    public async Task Enviar_ConfirmacaoFalha_NaoDeixaEnvioNemPedido()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Enviar_ConfirmacaoFalha_NaoDeixaEnvioNemPedido));
        ConvocadosParaAsBancasDeTeste bancas = await ComUmaBancaProntaAsync(candidata);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        PedidoDeEncaminhamentoNaConfirmacao confirmacoes = new(convocacao, impedir: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComInterceptador(confirmacoes);
        using HttpClient cliente = host.CreateClient();

        await EnviarPorAsync(candidata, convocacao, cliente, HttpStatusCode.InternalServerError, await ETagAsync(candidata, convocacao));

        confirmacoes.MensagensVistas.Should().BePositive("o pedido estava gravado na transação do envio");
        (await candidata.ConsultarAsync(db => db.PreenchimentosDoFormulario
            .AnyAsync(p => p.ConvocacaoId == convocacao && p.Situacao == SituacaoDoPreenchimento.Enviado))).Should().BeFalse();
        (await bancas.EncaminhamentosAsync(convocacao)).Should().BeEmpty();
    }

    private async Task<ConvocadosParaAsBancasDeTeste> ComUmaBancaProntaAsync(CandidataInscritaDeTeste candidata)
    {
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, candidata.Processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        return bancas;
    }

    private static async Task SalvarRascunhoETerEnvioRecusadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, HttpClient cliente)
    {
        using HttpResponseMessage rascunho = await candidata.SalvarAsync(convocacao, Habilitacao, new { }, await ETagAsync(candidata, convocacao));
        rascunho.StatusCode.Should().Be(HttpStatusCode.OK, await rascunho.Content.ReadAsStringAsync());
        await EnviarPorAsync(candidata, convocacao, cliente, HttpStatusCode.PreconditionFailed, "\"desatualizado\"");
    }

    private static async Task EnviarPorAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, HttpClient cliente, HttpStatusCode esperado, string etag, string? chave = null)
    {
        using HttpResponseMessage resposta = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag, chave, cliente);
        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> ConvocarNaAmplaAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nome) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComBancasNaHabilitacaoDeTeste.Montar(nome));
}
