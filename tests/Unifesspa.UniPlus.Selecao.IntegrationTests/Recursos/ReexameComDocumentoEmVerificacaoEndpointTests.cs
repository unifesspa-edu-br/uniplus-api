namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

/// <summary>O reexame com um documento já concluído e outro ainda em verificação de segurança.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexameComDocumentoEmVerificacaoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Conclusao_ComSegundoArquivoEmVerificacao_ConcluiOPrimeiroEMostraOSegundoAguardando()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        await cenario.RecorrerComDoisDocumentosEmVerificacaoAsync();
        using HttpResponseMessage conclusao = await cenario.EnviarConclusaoDoReexameAsync(cenario.ExigenciaDoLaudo);

        JsonElement corpo = await CenarioDoRecursoPeloEndpoint.LerAsync(conclusao, HttpStatusCode.Created);
        corpo.GetProperty("aguardandoVerificacao").GetInt32().Should().Be(1);
        JsonElement aberto = await AbrirAsync(cenario);
        aberto.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("AGUARDANDO_VERIFICACAO");
        ConferirSituacaoDoItem(aberto, cenario.ExigenciaDoLaudo, "CONCLUIDO");
        ConferirSituacaoDoItem(aberto, cenario.OutraExigencia, "AGUARDANDO_VERIFICACAO");
    }

    [Fact]
    public async Task Conclusao_DoPrimeiroComOSegundoEmVerificacao_RecusaComoArquivoEmVerificacao()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        await cenario.RecorrerComDoisDocumentosEmVerificacaoAsync();
        await cenario.ConcluirOReexameAsync(cenario.ExigenciaDoLaudo);

        using HttpResponseMessage repetida = await cenario.EnviarConclusaoDoReexameAsync(cenario.ExigenciaDoLaudo);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            repetida, HttpStatusCode.Conflict, "uniplus.selecao.recurso.arquivo_em_verificacao");
        (await ConclusoesDaBancaAsync(cenario)).Should().ContainSingle();
    }

    [Fact]
    public async Task Conclusao_DosDoisDepoisDeLiberarOSegundo_RecusaOPrimeiroJaConcluidoSemGravar()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        Guid[] arquivos = await cenario.RecorrerComDoisDocumentosEmVerificacaoAsync();
        await cenario.ConcluirOReexameAsync(cenario.ExigenciaDoLaudo);
        await cenario.LiberarArquivoAsync(arquivos[1]);

        using HttpResponseMessage resposta = await cenario.EnviarConclusaoDoReexameAsync(cenario.ExigenciaDoLaudo, cenario.OutraExigencia);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            resposta, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_desconhecido");
        (await ConclusoesDaBancaAsync(cenario)).Should().ContainSingle();
    }

    [Fact]
    public async Task Conclusao_DoSegundo_DepoisDaRecusaDosDois_MantemAConclusaoDoPrimeiro()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        Guid[] arquivos = await cenario.RecorrerComDoisDocumentosEmVerificacaoAsync();
        await cenario.ConcluirOReexameAsync(cenario.ExigenciaDoLaudo);
        IReadOnlyList<ReexameDeDocumento> doPrimeiro = await ConclusoesDaBancaAsync(cenario);
        await cenario.LiberarArquivoAsync(arquivos[1]);
        using HttpResponseMessage recusada = await cenario.EnviarConclusaoDoReexameAsync(
            cenario.ExigenciaDoLaudo, cenario.OutraExigencia);
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            recusada, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.parecer_da_banca.item_desconhecido");
        await cenario.ConcluirOReexameAsync(cenario.OutraExigencia);

        ConferirConclusaoPreservada(await ConclusoesDaBancaAsync(cenario), doPrimeiro, cenario.ExigenciaDoLaudo);
    }

    [Fact]
    public async Task Conclusao_SoDoSegundo_DepoisDeLiberado_ConcluiEReabreOConteudoParaABancaJulgadora()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarComDoisDocumentosAsync(fixture);
        Guid[] arquivos = await cenario.RecorrerComDoisDocumentosEmVerificacaoAsync();
        await cenario.ConcluirOReexameAsync(cenario.ExigenciaDoLaudo);
        using HttpResponseMessage antes = await cenario.EnviarConsultaComoBancaAsync(fixture.Factory, "conteudo");
        antes.StatusCode.Should().Be(HttpStatusCode.NotFound, await antes.Content.ReadAsStringAsync());
        await cenario.LiberarArquivoAsync(arquivos[1]);

        using HttpResponseMessage conclusao = await cenario.EnviarConclusaoDoReexameAsync(cenario.OutraExigencia);

        conclusao.StatusCode.Should().Be(HttpStatusCode.Created, await conclusao.Content.ReadAsStringAsync());
        JsonElement conteudo = await cenario.ConsultarComoBancaAsync("conteudo");
        ConferirConteudoConcluido(conteudo);
    }

    private static async Task<JsonElement> AbrirAsync(ResultadoIndeferidoNaAnaliseDeTeste cenario)
    {
        Guid recurso = await cenario.RecursoIdAsync();
        return await cenario.Leitura.CorpoAsync($"{Lista}/{recurso}", "reexame-de-recurso-aberto");
    }

    private static void ConferirSituacaoDoItem(JsonElement aberto, Guid exigenciaId, string situacao)
    {
        JsonElement item = aberto.GetProperty("itens").EnumerateArray()
            .Single(elemento => elemento.GetProperty("exigencia").GetProperty("id").GetGuid() == exigenciaId);
        item.GetProperty("situacaoDoReexame").GetProperty("codigo").GetString().Should().Be(situacao);
    }

    private static void ConferirConclusaoPreservada(
        IReadOnlyList<ReexameDeDocumento> depois, IReadOnlyList<ReexameDeDocumento> antes, Guid exigenciaDoLaudo)
    {
        antes.Should().ContainSingle();
        depois.Should().HaveCount(2);
        depois.Where(conclusao => conclusao.ExigenciaId == exigenciaDoLaudo).Should().BeEquivalentTo(antes);
    }

    private static void ConferirConteudoConcluido(JsonElement conteudo)
    {
        JsonElement recurso = conteudo.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        JsonElement[] documentos = [.. recurso.GetProperty("documentos").EnumerateArray()];
        documentos.Should().HaveCount(2);
        foreach (JsonElement documento in documentos)
        {
            JsonElement reexame = documento.GetProperty("reexames").EnumerateArray().Should().ContainSingle().Subject;
            reexame.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CONCLUIDO");
        }
    }

    private async Task<IReadOnlyList<ReexameDeDocumento>> ConclusoesDaBancaAsync(ResultadoIndeferidoNaAnaliseDeTeste cenario)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        Guid banca = cenario.Leitura.Cenario.Banca.BancaId;
        return await banco.ReexamesDeDocumento.AsNoTracking().Where(item => item.BancaId == banca).ToListAsync();
    }
}
