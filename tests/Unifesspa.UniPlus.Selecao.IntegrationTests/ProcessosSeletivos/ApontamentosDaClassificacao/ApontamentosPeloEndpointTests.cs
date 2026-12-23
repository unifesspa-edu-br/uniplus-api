namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ApontamentoPelaRota;

[Collection(CascadingCollection.Name)]
public sealed class ApontamentosPeloEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O registro devolve só o identificador e o instante, sem o texto, e a resposta não fica em cache")]
    public async Task Apontar_Aceito_DevolveSoORecibo()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);

        using HttpResponseMessage resposta = await banca.ApontarAsync(await banca.IntegranteAsync(), DaPessoa(calculo, pessoas[0]));

        string corpo = await resposta.Content.ReadAsStringAsync();
        (resposta.StatusCode, resposta.Headers.CacheControl!.NoStore).Should().Be((HttpStatusCode.OK, true), corpo);
        using JsonDocument recibo = JsonDocument.Parse(corpo);
        recibo.RootElement.EnumerateObject().Select(static p => p.Name).Should().BeEquivalentTo("apontamentoId", "apontadoEm");
        corpo.Should().NotContain("boletim");
    }

    [Fact(DisplayName = "O corpo acima de 16 KiB é recusado com 413 e nada é registrado")]
    public async Task Apontar_CorpoAcimaDoLimite_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);

        using HttpResponseMessage resposta = await banca.ApontarAsync(
            await banca.IntegranteAsync(), DaPessoa(calculo, pessoas[0], new string('a', 17 * 1024)));

        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await banca.Cenario.Contexto.ErrosApontadosNoCalculo.CountAsync(a => a.CalculoId == calculo.Id)).Should().Be(0);
    }

    [Fact(DisplayName = "Publicado o resultado do item, o apontamento é recusado com 409 e nada é registrado")]
    public async Task Apontar_ResultadoPublicado_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        await banca.Cenario.PublicarAsync(calculo);

        using HttpResponseMessage resposta = await banca.ApontarAsync(await banca.IntegranteAsync(), DaPessoa(calculo, pessoas[0]));

        await ExigirResultadoPublicadoAsync(resposta);
        (await banca.Cenario.Contexto.ErrosApontadosNoCalculo.CountAsync(a => a.CalculoId == calculo.Id)).Should().Be(0);
    }

    [Fact(DisplayName = "O apontamento que espera a publicação em curso do item a enxerga e é recusado")]
    public async Task Apontar_DuranteAPublicacao_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        string conta = await banca.IntegranteAsync();

        using HttpResponseMessage resposta = await PedirDuranteAPublicacaoAsync(
            banca, calculo, () => banca.ApontarAsync(conta, DaPessoa(calculo, pessoas[0])));

        await ExigirResultadoPublicadoAsync(resposta);
        (await banca.Cenario.Contexto.ErrosApontadosNoCalculo.CountAsync(a => a.CalculoId == calculo.Id)).Should().Be(0);
    }

    [Fact(DisplayName = "A pessoa fora do cálculo é recusada, e o mesmo erro sobre a mesma pessoa não se registra duas vezes")]
    public async Task Apontar_PessoaForaERepeticao_Recusa()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(7);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas[..6]);
        string conta = await banca.IntegranteAsync();

        using HttpResponseMessage fora = await banca.ApontarAsync(conta, DaPessoa(calculo, pessoas[6]));
        using HttpResponseMessage primeiro = await banca.ApontarAsync(conta, DaPessoa(calculo, pessoas[0]));
        using HttpResponseMessage repetido = await banca.ApontarAsync(conta, DaPessoa(calculo, pessoas[0]));

        await RecusasDosPareceresEndpointTests.ExigirRecusasAsync(
            fora, HttpStatusCode.UnprocessableEntity, ("inscricaoId", "inscricao_nao_disponivel"));
        primeiro.StatusCode.Should().Be(HttpStatusCode.OK);
        await RecusasDosPareceresEndpointTests.ExigirRecusasAsync(repetido, HttpStatusCode.Conflict, ("textoDoErro", "repetido"));
    }

    [Fact(DisplayName = "Dois integrantes apontam o mesmo erro ao mesmo tempo: só um é registrado")]
    public async Task Apontar_DoisIntegrantesAoMesmoTempo_SoUmRegistra()
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        Guid[] pessoas = await banca.Cenario.InscreverAsync(6);
        CalculoDaClassificacao calculo = await banca.Cenario.CalcularAsync(pessoas);
        (string primeiro, string segundo) = (await banca.IntegranteAsync(), await banca.IntegranteAsync());
        object corpo = new { calculoId = calculo.Id, textoDoErro = Texto };

        HttpStatusCode[] respostas = await DisputarAsync(
            banca, () => banca.ApontarAsync(primeiro, corpo), () => banca.ApontarAsync(segundo, corpo));

        respostas.Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await banca.Cenario.Contexto.ErrosApontadosNoCalculo.CountAsync(a => a.CalculoId == calculo.Id)).Should().Be(1);
    }

    [Theory(DisplayName = "Sem identidade o registro responde 401, e sem designação ou sem permissão a banca não é encontrada")]
    [InlineData("anonimo", HttpStatusCode.Unauthorized)]
    [InlineData("sem designação", HttpStatusCode.NotFound)]
    [InlineData("sem permissão", HttpStatusCode.NotFound)]
    public async Task Apontar_SemAcesso_NaoGrava(string caso, HttpStatusCode esperado)
    {
        await using BancaDoParecerPeloEndpoint banca = await BancaDoParecerPeloEndpoint.CriarAsync(fixture);
        string? conta = caso == "anonimo" ? null : Guid.NewGuid().ToString();
        if (caso == "sem designação")
            conta = await banca.ComPermissaoAsync();
        if (caso == "sem permissão")
            await banca.DesignarAsync(conta!);

        using HttpResponseMessage resposta = await banca.RequisitarAsync(
            HttpMethod.Post, banca.Rota(Recurso), conta, ("{", Guid.NewGuid().ToString()));

        resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
    }

    // A recusa única e sem campo vem na raiz do problema, sem a lista de erros.
    private static async Task ExigirResultadoPublicadoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("code").GetString().Should().EndWith(".resultado_ja_publicado");
    }

    // O teste segura o processo com a trava que a publicação usa, grava a publicação e só a confirma com o pedido à espera.
    private async Task<HttpResponseMessage> PedirDuranteAPublicacaoAsync(
        BancaDoParecerPeloEndpoint banca, CalculoDaClassificacao calculo, Func<Task<HttpResponseMessage>> pedir)
    {
        Guid processo = banca.Cenario.ProcessoId;
        Task<HttpResponseMessage> pedido;
        await using (IDbContextTransaction transacao = await banca.Cenario.Contexto.Database.BeginTransactionAsync())
        {
            await banca.Cenario.Contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo} FOR UPDATE");
            await banca.Cenario.PublicarAsync(calculo);
            pedido = pedir();
            await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(
                fixture.ConnectionString, ApoioDoBloqueioDaBanca.PidDoBackend(banca.Cenario.Contexto), "selecao.processos_seletivos");
            await transacao.CommitAsync();
        }

        return await pedido;
    }

    private static async Task<HttpStatusCode> SituacaoAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        return resposta.StatusCode;
    }

    // O primeiro pedido e o segundo esperam a trava do processo, que o teste segura até os dois estarem esperando.
    private async Task<HttpStatusCode[]> DisputarAsync(
        BancaDoParecerPeloEndpoint banca, Func<Task<HttpResponseMessage>> pedir, Func<Task<HttpResponseMessage>> pedirDeNovo)
    {
        Guid processo = banca.Cenario.ProcessoId;
        Task<HttpResponseMessage> primeiro, segundo;
        await using (IDbContextTransaction transacao = await banca.Cenario.Contexto.Database.BeginTransactionAsync())
        {
            await banca.Cenario.Contexto.Database.ExecuteSqlAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo} FOR NO KEY UPDATE");
            primeiro = pedir();
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "selecao.processos_seletivos");
            segundo = pedirDeNovo();
            await SessaoEsperandoBloqueio.AguardarVariasAsync(fixture.ConnectionString, "selecao.processos_seletivos", quantas: 2);
            await transacao.CommitAsync();
        }

        return [await SituacaoAsync(primeiro), await SituacaoAsync(segundo)];
    }
}
