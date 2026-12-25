namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AssuncaoPelaRotaDeTeste;

/// <summary>Na banca de pré-análise se assume o cadastro de quem já enviou, enquanto o prazo de envio está aberto; atribuir continua sem existir nela.</summary>
[Collection(CascadingCollection.Name)]
public sealed class AssuncaoNaPreAnaliseEndpointTests(CascadingFixture fixture)
{
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string SemEnvio = "uniplus.selecao.avaliacao.sem_envio";
    private const string PrazoEncerrado = "uniplus.selecao.pre_analise.prazo_encerrado";

    [Fact]
    public async Task Assumir_EnviadoDentroDoPrazo_Responde201EGravaQuemConfere()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        DesignacaoNaBanca designacao = await pessoa.HabilitarPessoaAsync();
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);
        await convocado.EnviarAsync(pessoa.Cenario.Designacoes.Contexto);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(convocado.Cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await pessoa.Cenario.AtribuicoesAsync(convocado.Cadastro)).Should().ContainSingle().Which.DesignacaoId.Should().Be(designacao.Id);
    }

    [Fact]
    public async Task Assumir_SemEnvio_Responde409SemAtribuir()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);

        await ConferirRecusasAsync(pessoa, convocado, HttpStatusCode.Conflict, SemEnvio);
    }

    [Fact]
    public async Task Assumir_SoComReenvioPedidoGravado_NaoContaComoEnvioDoFormulario()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);
        await convocado.EnviarAsync(pessoa.Cenario.Designacoes.Contexto, MotivoDoPreenchimento.ReenvioPedido);

        await ConferirRecusasAsync(pessoa, convocado, HttpStatusCode.Conflict, SemEnvio);
    }

    [Fact]
    public async Task Assumir_PrazoEncerradoESemEnvio_Responde422ComAsDuasRecusas()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario, prazoEncerrado: true);

        await ConferirRecusasAsync(pessoa, convocado, HttpStatusCode.UnprocessableEntity, PrazoEncerrado, SemEnvio);
    }

    [Fact]
    public async Task Assumir_PessoaDesignadaSoABancaDeAnalise_RespondeComoProcessoInexistente()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        CenarioDeDesignacaoParaAutorizacao designacoes = pessoa.Cenario.Designacoes;
        await designacoes.DesignarAsync(await designacoes.BancaDaEtapaAsync(), new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa.Conta), FuncaoNaBanca.Integrante);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);
        await convocado.EnviarAsync(designacoes.Contexto);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(convocado.Cadastro));

        await ConferirProcessoNaoEncontradoAsync(pessoa, convocado, resposta);
    }

    [Fact]
    public async Task Atribuir_PresidenciaDaPreAnalise_RespondeComoProcessoInexistente()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo);
        DesignacaoNaBanca presidencia = await pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);
        await convocado.EnviarAsync(pessoa.Cenario.Designacoes.Contexto);
        VinculosDaBanca banca = pessoa.Cenario.Banca;

        using HttpResponseMessage resposta = await pessoa.EnviarAsync(
            AtribuicaoPelaRotaDeTeste.RotaDe(pessoa.Cenario.ProcessoId, banca.FaseId, banca.EtapaId!.Value, banca.BancaId),
            new { avaliacaoIds = new[] { convocado.Cadastro }, designacaoId = presidencia.Id, justificativa = AtribuicaoPelaRotaDeTeste.Justificativa });

        await ConferirProcessoNaoEncontradoAsync(pessoa, convocado, resposta);
    }

    // Decidir, votar e devolver são da banca que analisa os cadastros, ainda que a pessoa tenha as permissões e conduza a de pré-análise.
    [Theory]
    [InlineData("pareceres")]
    [InlineData("votos")]
    [InlineData("encerramentos")]
    [InlineData("pareceres-da-votacao")]
    [InlineData("devolucoes")]
    public async Task Registrar_AtoDaBancaQueAnalisa_NaPreAnalise_RespondeComoProcessoInexistente(string ato)
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await CriarNaPreAnaliseAsync(fixture);
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo);
        await pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(pessoa.Cenario);
        await convocado.EnviarAsync(pessoa.Cenario.Designacoes.Contexto);
        string cadastro = pessoa.Rota(convocado.Cadastro)[..^"assuncao".Length];

        using HttpResponseMessage resposta = await pessoa.EnviarAsync(cadastro + ato, new { });

        await ConferirProcessoNaoEncontradoAsync(pessoa, convocado, resposta);
    }

    private static async Task ConferirProcessoNaoEncontradoAsync(
        AssuncaoPelaRotaDeTeste pessoa, ConvocadoDaPreAnaliseDeTeste convocado, HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be(ProcessoNaoEncontrado);
        (await pessoa.Cenario.AtribuicoesAsync(convocado.Cadastro)).Should().BeEmpty();
    }

    private static async Task ConferirRecusasAsync(
        AssuncaoPelaRotaDeTeste pessoa, ConvocadoDaPreAnaliseDeTeste convocado, HttpStatusCode status, params string[] codigos)
    {
        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(convocado.Cadastro));

        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be(codigos[0]);
        if (codigos.Length > 1)
            corpo.GetProperty("errors").EnumerateArray().Select(erro => erro.GetProperty("code").GetString()).Should().Equal(codigos);
        (await pessoa.Cenario.AtribuicoesAsync(convocado.Cadastro)).Should().BeEmpty();
    }
}
