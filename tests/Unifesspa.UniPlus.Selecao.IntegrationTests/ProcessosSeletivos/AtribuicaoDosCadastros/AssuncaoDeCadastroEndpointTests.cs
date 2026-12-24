namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AssuncaoPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AssuncaoDeCadastroEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Assumir_CadastroLivre_Responde201EGravaQuemAvalia()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture);
        DesignacaoNaBanca designacao = await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        AtribuicaoDaAvaliacao gravada = (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle().Subject;
        gravada.DesignacaoId.Should().Be(designacao.Id);
        ConferirCorpo(await CorpoAsync(resposta), gravada);
        (await pessoa.Cenario.CadastroAsync(cadastro)).AtribuicaoVigenteId.Should().Be(gravada.Id);
    }

    [Fact]
    public async Task Assumir_MesmaChaveDeNovo_DevolveAMesmaRespostaSemOutraAtribuicao()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await pessoa.AssumirAsync(pessoa.Rota(cadastro), chave);
        using HttpResponseMessage repetida = await pessoa.AssumirAsync(pessoa.Rota(cadastro), chave);

        repetida.StatusCode.Should().Be(HttpStatusCode.Created, await repetida.Content.ReadAsStringAsync());
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle();
    }

    [Fact]
    public async Task Assumir_SemChaveDeIdempotencia_Responde400()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro), comChave: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assumir_CadastroInexistenteOuDeOutraBanca_Responde404DoCadastro(bool deOutraBanca)
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = deOutraBanca ? (await EncaminhamentosDeTeste.GravarUmAsync(pessoa.Cenario.Designacoes)).Id : Guid.NewGuid();

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.avaliacao.nao_encontrada");
        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Assumir_EnvioDaChamadaEmAndamento_Responde409SemAtribuir()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync(fimDoEnvio: DateTimeOffset.UtcNow.AddDays(3));

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, await resposta.Content.ReadAsStringAsync());
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.avaliacao.envio_em_andamento");
        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Assumir_VariasRecusasJuntas_RespondeAPrimeiraETodasEmErrors()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarAsync(fixture, limite: 1, forma: "MANUAL");
        Guid cadastro = await pessoa.Cenario.NovoCadastroComAsync(await pessoa.HabilitarPessoaAsync());

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.nao_permite_assumir");
        corpo.GetProperty("errors").EnumerateArray().Select(erro => erro.GetProperty("code").GetString()).Should().Equal(
            "uniplus.selecao.banca.nao_permite_assumir", "uniplus.selecao.avaliacao.ja_atribuida", "uniplus.selecao.avaliacao.limite_atingido");
    }

    private static void ConferirCorpo(JsonElement corpo, AtribuicaoDaAvaliacao gravada)
    {
        corpo.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo("avaliacaoId", "atribuicaoId", "atribuidaEm");
        corpo.GetProperty("avaliacaoId").GetGuid().Should().Be(gravada.AvaliacaoId);
        corpo.GetProperty("atribuicaoId").GetGuid().Should().Be(gravada.Id);
        corpo.GetProperty("atribuidaEm").GetDateTimeOffset().Should().Be(gravada.AtribuidaEm);
    }
}
