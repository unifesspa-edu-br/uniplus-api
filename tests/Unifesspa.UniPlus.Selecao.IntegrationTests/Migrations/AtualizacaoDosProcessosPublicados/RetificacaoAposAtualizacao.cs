namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class RetificacaoAposAtualizacao
{
    internal static async Task ConferirAnaliseAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = await PedidoDeAnaliseDeTeste.PedidoAsync(cliente, processo);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    internal static async Task ConferirEnvioAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        Guid documento = await CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().NotBeNull();
    }

    private static async Task<Guid> CriarDocumentoAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TimeProvider relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('a', 64), relogio).IsSuccess.Should().BeTrue();
        await banco.DocumentosAPublicar.AddAsync(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }
}
