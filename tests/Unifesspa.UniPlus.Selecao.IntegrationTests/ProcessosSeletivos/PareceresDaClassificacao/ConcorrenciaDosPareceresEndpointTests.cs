namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Uma transação do teste segura o processo enquanto o pedido espera, já com o acesso decidido: o que ela confirma é o que o pedido
/// encontra depois da trava.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConcorrenciaDosPareceresEndpointTests(CascadingFixture fixture)
{
    private const string TravaDoProcesso = "selecao.processos_seletivos";

    [Fact(DisplayName = "Dois integrantes com conteúdos diferentes para a mesma pessoa: os dois são registrados, e o segundo substitui o primeiro")]
    public async Task Emitir_DoisIntegrantesComConteudosDiferentes_UmSubstituiOOutro()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        HttpStatusCode[] respostas = await DisputarAsync(banca, "Primeira fundamentação fictícia", "Segunda fundamentação fictícia");

        respostas.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
        List<ParecerDaClassificacao> pareceres = await banca.Cenario.LerPareceresAsync();
        pareceres.Should().HaveCount(2);
        pareceres.Should().ContainSingle(parecer => pareceres.Any(outro => outro.Id == parecer.SubstituiId));
    }

    [Fact(DisplayName = "Dois integrantes com o mesmo conteúdo para a mesma pessoa: só um é registrado, e o outro recebe que o parecer já foi dado")]
    public async Task Emitir_DoisIntegrantesComOMesmoConteudo_SoUmRegistra()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        HttpStatusCode[] respostas = await DisputarAsync(banca, "Mesma fundamentação fictícia", "Mesma fundamentação fictícia");

        respostas.Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity]);
        (await banca.Cenario.LerPareceresAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "O pedido que esperou um cálculo novo ser registrado recebe que o cálculo dele foi substituído")]
    public async Task Emitir_DuranteCalculoNovo_CalculoSubstituido()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();

        using HttpResponseMessage resposta = await EsperarATravaAsync(banca,
            () => banca.FavoravelAsync(conta, calculo, pessoas[0]), () => banca.Cenario.CalcularAsync(pessoas));

        await RecusasDosPareceresEndpointTests.ExigirRecusasAsync(resposta, HttpStatusCode.Conflict, ("calculoId", "calculo_substituido"));
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A designação encerrada depois do acesso decidido e antes da trava impede o registro")]
    public async Task Emitir_DesignacaoEncerradaDuranteAEspera_DesignacaoMudou()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.ComPermissaoAsync();
        Guid designacaoId = (await banca.DesignarAsync(conta)).Id;

        using HttpResponseMessage resposta = await EsperarATravaAsync(banca,
            () => banca.FavoravelAsync(conta, calculo, pessoas[0]), () => RevogarAsync(banca, designacaoId, conta));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("uniplus.selecao.ato_da_banca.designacao_mudou");
        (await banca.Cenario.LerPareceresAsync()).Should().BeEmpty();
    }

    private static async Task RevogarAsync(BancaDoParecerPeloEndpoint banca, Guid designacaoId, string conta)
    {
        DesignacaoNaBanca designacao = await banca.Cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(d => d.Id == designacaoId);
        designacao.Revogar(new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await banca.Cenario.Contexto.SaveChangesAsync();
    }

    private async Task<HttpStatusCode[]> DisputarAsync(BancaDoParecerPeloEndpoint banca, string primeiroTexto, string segundoTexto)
    {
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        (string primeiro, string segundo) = (await banca.IntegranteAsync(), await banca.IntegranteAsync());
        Task<HttpResponseMessage> outra = Task.FromResult(new HttpResponseMessage());
        using HttpResponseMessage resposta = await EsperarATravaAsync(banca,
            () => banca.DesfavoravelAsync(primeiro, calculo, primeiroTexto, pessoas[5]),
            () =>
            {
                outra = banca.DesfavoravelAsync(segundo, calculo, segundoTexto, pessoas[5]);
                return SessaoEsperandoBloqueio.AguardarVariasAsync(fixture.ConnectionString, TravaDoProcesso, quantas: 2);
            });
        using HttpResponseMessage daOutra = await outra;
        return [resposta.StatusCode, daOutra.StatusCode];
    }

    private async Task<HttpResponseMessage> EsperarATravaAsync(
        BancaDoParecerPeloEndpoint banca, Func<Task<HttpResponseMessage>> pedir, Func<Task> enquantoEspera)
    {
        Guid processo = banca.Cenario.ProcessoId;
        await using IDbContextTransaction transacao = await banca.Cenario.Contexto.Database.BeginTransactionAsync();
        await banca.Cenario.Contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo} FOR NO KEY UPDATE");
        Task<HttpResponseMessage> pedido = pedir();
        await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, TravaDoProcesso);
        await enquantoEspera();
        await transacao.CommitAsync();
        return await pedido;
    }
}
