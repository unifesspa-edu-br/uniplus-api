namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AssuncaoPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AtribuicaoDeCadastrosEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Atribuir_CadastroLivreECadastroDeOutraPessoa_Responde201EGravaOHistorico(FuncaoNaBanca funcao)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture, forma: "MANUAL");
        await atribuicao.HabilitarAsync(funcao);
        Guid livre = await atribuicao.Cenario.NovoCadastroAsync();
        Guid deOutra = await atribuicao.Cenario.NovoCadastroComAsync(await atribuicao.Cenario.DesignarAsync(new("emissor", "outra")));
        Guid? anterior = (await atribuicao.Cenario.CadastroAsync(deOutra)).AtribuicaoVigenteId;

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(livre, deOutra);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        ConferirCabecalhos(resposta);
        AtribuicaoDaAvaliacao[] vigentes = [await VigenteAsync(atribuicao, livre), await VigenteAsync(atribuicao, deOutra)];
        vigentes.Select(vigente => vigente.AtribuicaoAnteriorId).Should().Equal([null, anterior]);
        vigentes.Should().OnlyContain(vigente => vigente.DesignacaoId == atribuicao.Destino.Id && vigente.AtribuidaPorContaId == atribuicao.Pessoa.Conta);
        ConferirCorpo(await CorpoAsync(resposta), vigentes);
    }

    private static void ConferirCabecalhos(HttpResponseMessage resposta)
    {
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.cadastros-atribuidos.v1+json");
    }

    [Fact]
    public async Task Atribuir_CadastroLivre_GuardaAJustificativaCifradaEQueSeDecifra()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        AtribuicaoDaAvaliacao gravada = await VigenteAsync(atribuicao, cadastro);
        System.Text.Encoding.UTF8.GetString(gravada.Justificativa!.ParaBytes()).Should().NotContain(AtribuicaoPelaRotaDeTeste.Justificativa);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ICifradorDeTextoSensivel cifrador = escopo.ServiceProvider.GetRequiredService<ICifradorDeTextoSensivel>();
        (await cifrador.DecifrarAsync(gravada.Justificativa!, CancellationToken.None)).ParaTexto().Should().Be(AtribuicaoPelaRotaDeTeste.Justificativa);
    }

    [Fact]
    public async Task Atribuir_MesmaChaveDeNovo_DevolveAMesmaRespostaSemOutraAtribuicao()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, atribuicao.Corpo(cadastro), chave);
        using HttpResponseMessage repetida = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, atribuicao.Corpo(cadastro), chave);

        repetida.StatusCode.Should().Be(HttpStatusCode.Created, await repetida.Content.ReadAsStringAsync());
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle();
    }

    [Fact]
    public async Task Atribuir_SemChaveDeIdempotencia_Responde400()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, atribuicao.Corpo(cadastro), comChave: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_IdentificadorIlegivel_Responde400SemRepetirAJustificativa()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota,
            new { avaliacaoIds = new[] { "ilegivel" }, designacaoId = atribuicao.Destino.Id, justificativa = AtribuicaoPelaRotaDeTeste.Justificativa });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(AtribuicaoPelaRotaDeTeste.Justificativa);
    }

    [Fact]
    public async Task Atribuir_CorpoSemNenhumCampo_Responde422ComAsTresRecusas()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, new { });

        await ConferirRecusasAsync(resposta, HttpStatusCode.UnprocessableEntity,
            ("avaliacaoIds", "uniplus.selecao.avaliacao.nenhuma_informada"), ("designacaoId", "uniplus.validacao.obrigatorio"),
            ("justificativa", "uniplus.selecao.avaliacao.justificativa_invalida"));
    }

    [Fact]
    public async Task Atribuir_CadastroDeOutraBancaJuntoDeUmDaBanca_Responde404SemAtribuirNenhum()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid daBanca = await atribuicao.Cenario.NovoCadastroAsync();
        Guid deOutraBanca = (await EncaminhamentosDeTeste.GravarUmAsync(atribuicao.Cenario.Designacoes)).Id;

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(daBanca, deOutraBanca);

        await ConferirRecusasAsync(resposta, HttpStatusCode.NotFound, ("avaliacaoIds[1]", "uniplus.selecao.avaliacao.nao_encontrada"));
        (await atribuicao.Cenario.AtribuicoesAsync(daBanca, deOutraBanca)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_UmaDasChamadasComOEnvioEmAndamento_Responde409SemAtribuirNenhum()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid encerrado = await atribuicao.Cenario.NovoCadastroAsync();
        Guid emAndamento = await atribuicao.Cenario.NovoCadastroAsync(fimDoEnvio: DateTimeOffset.UtcNow.AddDays(3));

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(encerrado, emAndamento);

        await ConferirRecusasAsync(resposta, HttpStatusCode.Conflict, ("avaliacaoIds[1]", "uniplus.selecao.avaliacao.envio_em_andamento"));
        (await atribuicao.Cenario.AtribuicoesAsync(encerrado, emAndamento)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_CadastroJaComAPessoaEOutroAcimaDoLimite_RespondeAPrimeiraRecusaETodasEmErrors()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture, limite: 1);
        await atribuicao.HabilitarAsync();
        Guid livre = await atribuicao.Cenario.NovoCadastroAsync();
        Guid comODestino = await atribuicao.Cenario.NovoCadastroComAsync(atribuicao.Destino);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(livre, comODestino);

        await ConferirRecusasAsync(resposta, HttpStatusCode.Conflict,
            ("avaliacaoIds[1]", "uniplus.selecao.avaliacao.ja_atribuida"), (null, "uniplus.selecao.avaliacao.limite_atingido"));
        (await atribuicao.Cenario.AtribuicoesAsync(livre)).Should().BeEmpty();
    }

    private static async Task<AtribuicaoDaAvaliacao> VigenteAsync(AtribuicaoPelaRotaDeTeste atribuicao, Guid cadastro)
    {
        Guid? vigente = (await atribuicao.Cenario.CadastroAsync(cadastro)).AtribuicaoVigenteId;
        return (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Single(registro => registro.Id == vigente);
    }

    private static async Task ConferirRecusasAsync(HttpResponseMessage resposta, HttpStatusCode status, params (string? Campo, string Codigo)[] recusas)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be(recusas[0].Codigo);
        corpo.GetProperty("errors").EnumerateArray().Select(erro => (Campo(erro), erro.GetProperty("code").GetString()!)).Should().Equal(recusas);
    }

    private static string? Campo(JsonElement erro) =>
        erro.TryGetProperty("field", out JsonElement campo) && campo.ValueKind == JsonValueKind.String ? campo.GetString() : null;

    private static void ConferirCorpo(JsonElement corpo, AtribuicaoDaAvaliacao[] vigentes)
    {
        corpo.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo("atribuidaEm", "atribuicoes");
        vigentes.Should().OnlyContain(vigente => vigente.AtribuidaEm == corpo.GetProperty("atribuidaEm").GetDateTimeOffset());
        JsonElement[] atribuicoes = [.. corpo.GetProperty("atribuicoes").EnumerateArray()];
        atribuicoes.Should().AllSatisfy(item => item.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo("avaliacaoId", "atribuicaoId"));
        atribuicoes.Select(item => (item.GetProperty("avaliacaoId").GetGuid(), item.GetProperty("atribuicaoId").GetGuid()))
            .Should().Equal(vigentes.Select(vigente => (vigente.AvaliacaoId, vigente.Id)));
    }
}
