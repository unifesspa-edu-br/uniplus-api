namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>A atribuição e a conclusão do mesmo cadastro ao mesmo tempo: a segunda espera a primeira e é recusada pelo que ela gravou.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DistribuicaoDuranteAConclusaoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Atribuir_ConclusaoAindaNaoConfirmada_EsperaERecusaOCadastroConcluido()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(nameof(Atribuir_ConclusaoAindaNaoConfirmada_EsperaERecusaOCadastroConcluido));
        object pedido = await PrepararAsync(caso);
        await using AtribuicaoPelaRotaDeTeste atribuicao = await PrepararPresidenciaAsync(caso);

        using HttpResponseMessage resposta = await AtribuirDuranteAConclusaoAsync(caso, atribuicao, pedido);

        await ConferirRecusaAsync(resposta, "uniplus.selecao.pre_analise.ja_concluida");
        await ConferirConclusaoAsync(caso);
    }

    [Fact]
    public async Task Concluir_AtribuicaoAindaNaoConfirmada_EsperaERecusaQuemNaoTemMaisOCadastro()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await CriarAsync(nameof(Concluir_AtribuicaoAindaNaoConfirmada_EsperaERecusaQuemNaoTemMaisOCadastro));
        object pedido = await PrepararAsync(caso);
        await using AtribuicaoPelaRotaDeTeste atribuicao = await PrepararPresidenciaAsync(caso);

        using HttpResponseMessage resposta = await ConcluirDuranteAAtribuicaoAsync(caso, atribuicao, pedido);

        await ConferirRecusaAsync(resposta, "uniplus.selecao.avaliacao.nao_atribuida_a_voce");
        await ConferirRedistribuicaoAsync(caso, atribuicao.Destino);
    }

    private Task<ConvocadaNaPreAnaliseDeTeste> CriarAsync(string nome) => ConvocadaNaPreAnaliseDeTeste.CriarAsync(fixture, nome);

    private async Task<AtribuicaoPelaRotaDeTeste> PrepararPresidenciaAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.SobreAsync(new(fixture, caso.Avaliadora.Cenario));
        await atribuicao.HabilitarAsync();
        return atribuicao;
    }

    private async Task<HttpResponseMessage> AtribuirDuranteAConclusaoAsync(
        ConvocadaNaPreAnaliseDeTeste caso, AtribuicaoPelaRotaDeTeste atribuicao, object pedido)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaConclusao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Candidata.HostComPausa(retencao));
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));
        return await EnquantoOutroEsperaAsync(retencao,
            PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag, (retido, Guid.NewGuid().ToString())),
            () => AtribuirAsync(caso, atribuicao, paciente));
    }

    private async Task<HttpResponseMessage> ConcluirDuranteAAtribuicaoAsync(
        ConvocadaNaPreAnaliseDeTeste caso, AtribuicaoPelaRotaDeTeste atribuicao, object pedido)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaRedistribuicao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Candidata.HostComPausa(retencao));
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));
        return await EnquantoOutroEsperaAsync(retencao, AtribuirAsync(caso, atribuicao, retido),
            () => PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag, (paciente, Guid.NewGuid().ToString())));
    }

    private async Task<HttpResponseMessage> EnquantoOutroEsperaAsync(
        RetencaoDaConfirmacaoDeTeste retencao, Task<HttpResponseMessage> primeiro, Func<Task<HttpResponseMessage>> outro)
    {
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(primeiro, async () =>
        {
            esperando = outro();
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "FOR NO KEY UPDATE OF avaliacao");
            esperando.IsCompleted.Should().BeFalse();
        }, HttpStatusCode.Created);
        return await esperando!;
    }

    private static Task<HttpResponseMessage> AtribuirAsync(ConvocadaNaPreAnaliseDeTeste caso, AtribuicaoPelaRotaDeTeste atribuicao,
        WebApplicationFactory<HostAssemblyMarker> host) =>
        atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, atribuicao.Corpo(caso.Convocado.Cadastro), host: host);

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain(codigo);
    }

    private static async Task ConferirConclusaoAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        AtribuicaoDaAvaliacao atribuicao = (await caso.Avaliadora.Cenario.AtribuicoesAsync(caso.Convocado.Cadastro)).Should().ContainSingle().Subject;
        AvaliacaoDaConvocacao cadastro = await caso.Avaliadora.Cenario.CadastroAsync(caso.Convocado.Cadastro);
        atribuicao.DesignacaoId.Should().Be(caso.Designacao.Id);
        cadastro.AtribuicaoVigenteId.Should().Be(atribuicao.Id);
        cadastro.DesignacaoId.Should().Be(caso.Designacao.Id);
        (await ConclusoesAsync(caso)).Should().ContainSingle().Which.AtribuicaoId.Should().Be(atribuicao.Id);
    }

    private static async Task ConferirRedistribuicaoAsync(ConvocadaNaPreAnaliseDeTeste caso, DesignacaoNaBanca destino)
    {
        List<AtribuicaoDaAvaliacao> atribuicoes = await caso.Avaliadora.Cenario.AtribuicoesAsync(caso.Convocado.Cadastro);
        atribuicoes.Should().HaveCount(2);
        AtribuicaoDaAvaliacao inicial = atribuicoes.Single(atribuicao => atribuicao.DesignacaoId == caso.Designacao.Id);
        AtribuicaoDaAvaliacao atual = atribuicoes.Single(atribuicao => atribuicao.DesignacaoId == destino.Id);
        AvaliacaoDaConvocacao cadastro = await caso.Avaliadora.Cenario.CadastroAsync(caso.Convocado.Cadastro);
        atual.AtribuicaoAnteriorId.Should().Be(inicial.Id);
        cadastro.AtribuicaoVigenteId.Should().Be(atual.Id);
        cadastro.DesignacaoId.Should().Be(destino.Id);
        (await ConclusoesAsync(caso)).Should().BeEmpty();
    }

    private static Task<List<ConclusaoDaPreAnalise>> ConclusoesAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        caso.Candidata.ConsultarAsync(banco => banco.Set<ConclusaoDaPreAnalise>().AsNoTracking()
            .Where(conclusao => conclusao.AvaliacaoId == caso.Convocado.Cadastro).ToListAsync());
}
