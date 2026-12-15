namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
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
        await ConferirRecusaSemMotivoFavoravelAsync(cliente, servicos, processo, corpo);
        await MotivosDaHomologacaoSemeados.NoCadastroAsync(servicos, MotivosDaHomologacaoDeTeste.CodigoFavoravel);
        IncluirMotivoFavoravel(corpo["configuracao"]!.AsObject());
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().NotBeNull();
    }

    private static async Task ConferirRecusaSemMotivoFavoravelAsync(HttpClient cliente, IServiceProvider servicos, Guid processo, JsonObject corpo)
    {
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        (int Versoes, int Atos, int Motivos) contagens = await ContarRegistrosAsync(servicos, processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("cobertura_insuficiente");
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, original).Should().BeTrue();
        etagAtual.Should().Be(etag);
        (await ContarRegistrosAsync(servicos, processo)).Should().Be(contagens);
    }

    private static async Task<(int Versoes, int Atos, int Motivos)> ContarRegistrosAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int versoes = await banco.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo);
        int atos = await banco.AtosDoProcesso.CountAsync(a => a.ProcessoSeletivoId == processo);
        int motivos = await banco.MotivosDeDecisaoDoProcesso.CountAsync(m => m.ProcessoSeletivoId == processo);
        return (versoes, atos, motivos);
    }

    private static void IncluirMotivoFavoravel(JsonObject configuracao)
    {
        JsonNode fase = configuracao["cronograma"]!["fases"]!.AsArray().Single(item => item!["regraDeHomologacao"] is not null)!;
        configuracao["motivosDeDecisao"]!.AsArray().Add(new JsonObject
        {
            ["faseChave"] = fase["chave"]!.GetValue<string>(),
            ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES",
            ["codigo"] = MotivosDaHomologacaoDeTeste.CodigoFavoravel,
            ["justificativaDaInclusao"] = "Inclusão prevista na retificação.",
        });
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
