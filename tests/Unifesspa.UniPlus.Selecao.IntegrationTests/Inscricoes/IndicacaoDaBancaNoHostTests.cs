namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A indicação pela unidade no host real, numa análise com duas bancas em modo manual.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IndicacaoDaBancaNoHostTests(CascadingFixture fixture)
{
    private readonly string _conta = $"unidade.ficticia.{Guid.NewGuid():N}";

    [Fact(DisplayName = "A indicação grava a banca escolhida para as pessoas do pedido")]
    public async Task Indicar_DuasPessoas_GravaABancaEscolhida()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_DuasPessoas_GravaABancaEscolhida));
        Guid[] convocacoes = [.. (await cenario.Convocados.ConvocarAsync(2)).Select(static envio => envio.ConvocacaoId)];
        string rota = await cenario.RotaAsync(convocacoes[0]);

        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[1], convocacoes);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await CorpoAsync(resposta)).GetProperty("quantidade").GetInt32().Should().Be(2);
        await ConferirIndicadasAsync(cenario, convocacoes, cenario.Convocados.Bancas[1], _conta);
    }

    [Fact(DisplayName = "Com uma pessoa sem envio concluído, a indicação é recusada na posição dela e ninguém é gravado")]
    public async Task Indicar_UmaSemEnvio_NaoGravaNinguem()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_UmaSemEnvio_NaoGravaNinguem));
        Guid[] convocacoes = [.. (await cenario.Convocados.ConvocarAsync(2)).Select(static envio => envio.ConvocacaoId)];
        await cenario.VoltarAoRascunhoAsync(convocacoes[1]);
        string rota = await cenario.RotaAsync(convocacoes[0]);

        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], convocacoes);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.indicacao_de_banca.envio_nao_concluido");
        corpo.GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("convocacaoIds[1]");
        (await cenario.Convocados.EncaminhamentosAsync(convocacoes)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A pessoa de outra chamada é recusada na posição dela e ninguém é gravado")]
    public async Task Indicar_PessoaDeOutraChamada_NaoGravaNinguem()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_PessoaDeOutraChamada_NaoGravaNinguem));
        Guid daChamada = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        Guid deOutra = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        string rota = await cenario.RotaAsync(daChamada);

        using HttpResponseMessage resposta = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [daChamada, deOutra]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CorpoAsync(resposta)).GetProperty("errors")[0].GetProperty("field").GetString().Should().Be("convocacaoIds[1]");
        (await cenario.Convocados.EncaminhamentosAsync(daChamada, deOutra)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que a retificação inclui depois da chamada só pode ser indicada aos convocados das chamadas seguintes")]
    public async Task Indicar_BancaIncluidaDepoisDaChamada_ValeSoNasChamadasSeguintes()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_BancaIncluidaDepoisDaChamada_ValeSoNasChamadasSeguintes));
        Guid daAnterior = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        Guid incluida = await IncluirBancaProntaAsync(cenario);
        Guid daSeguinte = (await cenario.Convocados.ConvocarAsync(1)).Single().ConvocacaoId;
        string rotaAnterior = await cenario.RotaAsync(daAnterior);

        using HttpResponseMessage recusada = await IndicarAsync(cenario, rotaAnterior, incluida, [daAnterior]);
        using HttpResponseMessage mantida = await IndicarAsync(cenario, rotaAnterior, cenario.Convocados.Bancas[1], [daAnterior]);
        using HttpResponseMessage aceita = await IndicarAsync(cenario, await cenario.RotaAsync(daSeguinte), incluida, [daSeguinte]);

        await ConferirBancaDeOutraAnaliseAsync(recusada);
        new[] { mantida.StatusCode, aceita.StatusCode }.Should().Equal(HttpStatusCode.Created, HttpStatusCode.Created);
        (await cenario.Convocados.EncaminhamentosAsync(daAnterior)).Single().BancaId.Should().Be(cenario.Convocados.Bancas[1]);
        (await cenario.Convocados.EncaminhamentosAsync(daSeguinte)).Single().BancaId.Should().Be(incluida);
    }

    [Fact(DisplayName = "Quem tem um dado faltando na inscrição tem a indicação recusada")]
    public async Task Indicar_DadoAusente_Recusa()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_DadoAusente_Recusa), publicoPorResposta: true);
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage recusada = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId]);

        recusada.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CorpoAsync(recusada)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.indicacao_de_banca.dado_ausente_na_inscricao");
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma chave de idempotência devolve a resposta gravada sem indicar outra vez")]
    public async Task Indicar_MesmaChave_DevolveAMesmaResposta()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_MesmaChave_DevolveAMesmaResposta));
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId], chave);
        using HttpResponseMessage repetida = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId], chave);

        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Duas indicações ao mesmo tempo da mesma pessoa, a bancas diferentes, deixam uma só banca")]
    public async Task Indicar_MesmaPessoaAoMesmoTempo_FicaComUmaBanca()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_MesmaPessoaAoMesmoTempo_FicaComUmaBanca));
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            cenario.Convocados.Bancas.Select(banca => IndicarAsync(cenario, rota, banca, [pessoa.ConvocacaoId])));

        respostas.Select(static resposta => resposta.StatusCode).Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await CorpoAsync(respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict))).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.indicacao_de_banca.ja_tem_banca");
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
    }

    [Fact(DisplayName = "Duas pessoas indicando ao mesmo tempo as mesmas cem convocações deixam todas com a banca de uma só delas")]
    public async Task Indicar_CemAoMesmoTempoPorDuasPessoas_FicamComAsEscolhasDeUmaSo()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_CemAoMesmoTempoPorDuasPessoas_FicamComAsEscolhasDeUmaSo));
        string outraConta = $"unidade.ficticia.{Guid.NewGuid():N}";
        await ConcederAIndicacaoAsync(outraConta);
        Guid[] convocacoes = [.. (await cenario.Convocados.ConvocarAsync(100)).Select(static envio => envio.ConvocacaoId)];
        string rota = await cenario.RotaAsync(convocacoes[0]);

        HttpResponseMessage[] respostas = await Task.WhenAll(
            IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], convocacoes),
            IndicarAsync(cenario, rota, cenario.Convocados.Bancas[1], [.. convocacoes.OrderDescending()], conta: outraConta));

        respostas.Select(static resposta => resposta.StatusCode).Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (int banca, string conta) = respostas[0].StatusCode == HttpStatusCode.Created ? (0, _conta) : (1, outraConta);
        await ConferirIndicadasAsync(cenario, convocacoes, cenario.Convocados.Bancas[banca], conta);
        foreach (HttpResponseMessage resposta in respostas) resposta.Dispose();
    }

    [Fact(DisplayName = "Sem a permissão na unidade da fase, a indicação responde como processo inexistente")]
    public async Task Indicar_SemPermissao_RespondeNaoEncontrado()
    {
        Cenario cenario = await PrepararAsync(nameof(Indicar_SemPermissao_RespondeNaoEncontrado), comPermissao: false);
        EnvioAConferir pessoa = (await cenario.Convocados.ConvocarAsync(1)).Single();
        string rota = await cenario.RotaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage indicacao = await IndicarAsync(cenario, rota, cenario.Convocados.Bancas[0], [pessoa.ConvocacaoId]);

        indicacao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await cenario.Convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    private static async Task ConferirIndicadasAsync(Cenario cenario, Guid[] convocacoes, Guid banca, string conta)
    {
        List<EncaminhamentoDaConvocacao> gravados = await cenario.Convocados.EncaminhamentosAsync(convocacoes);
        gravados.Select(static gravado => gravado.ConvocacaoId).Should().BeEquivalentTo(convocacoes);
        gravados.Should().OnlyContain(gravado => gravado.BancaId == banca && gravado.EncaminhadaPor == conta);
    }

    private static async Task<Guid> IncluirBancaProntaAsync(Cenario cenario)
    {
        Guid incluida = await cenario.Convocados.RetificarComMaisUmaBancaAsync();
        await cenario.Convocados.DesignarAsync(incluida);
        return incluida;
    }

    private static async Task ConferirBancaDeOutraAnaliseAsync(HttpResponseMessage recusada)
    {
        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement erro = (await CorpoAsync(recusada)).GetProperty("errors")[0];
        erro.GetProperty("field").GetString().Should().Be("bancaId");
        erro.GetProperty("code").GetString().Should().Be("uniplus.selecao.indicacao_de_banca.banca_de_outra_analise");
    }

    /// <summary>A análise das duas bancas do processo é identificada pela primeira delas.</summary>
    private async Task<Cenario> PrepararAsync(string nome, bool comPermissao = true, bool publicoPorResposta = false)
    {
        ConvocadosParaAsBancasDeTeste convocados = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, publicoPorResposta: publicoPorResposta);
        foreach (Guid banca in convocados.Bancas) await convocados.DesignarAsync(banca);
        if (comPermissao) await ConcederAIndicacaoAsync(_conta);
        return new(convocados);
    }

    private Task<Guid> ConcederAIndicacaoAsync(string conta) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, conta, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.BancasIndicar.Codigo);

    private Task<HttpResponseMessage> IndicarAsync(Cenario cenario, string rota, Guid banca, Guid[] convocacoes, string? chave = null, string? conta = null) =>
        EnviarAsync(HttpMethod.Post, $"{rota}/indicacoes-de-banca",
            new { analiseId = cenario.Convocados.Bancas[0], bancaId = banca, convocacaoIds = convocacoes }, chave ?? Guid.NewGuid().ToString(), conta);

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object corpo, string chave, string? conta)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Content = JsonContent.Create(corpo);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta ?? _conta);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }

    private sealed record Cenario(ConvocadosParaAsBancasDeTeste Convocados)
    {
        internal Task<int> VoltarAoRascunhoAsync(Guid convocacaoId) => Convocados.NoBancoAsync(db => db.PreenchimentosDoFormulario
            .Where(p => p.ConvocacaoId == convocacaoId)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Situacao, SituacaoDoPreenchimento.Rascunho).SetProperty(x => x.EnviadoEm, (DateTimeOffset?)null)));

        internal Task<string> RotaAsync(Guid convocacaoId) => Convocados.RotaDaChamadaAsync(convocacaoId);
    }
}
