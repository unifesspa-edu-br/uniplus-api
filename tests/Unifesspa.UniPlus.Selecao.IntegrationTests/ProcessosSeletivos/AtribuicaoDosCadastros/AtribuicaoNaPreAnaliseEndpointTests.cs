namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AssuncaoPelaRotaDeTeste;
using static PreAnalisePelaRotaDeTeste;

/// <summary>Quem passa os cadastros da banca de pré-análise a outra pessoa, e quais deles. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AtribuicaoNaPreAnaliseEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Atribuir_ViceOuQuemSubstituiAPresidencia_VeAsPessoasEmExercicioEPassaOCadastro(bool substituta)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture);
        if (substituta) await SubstituirAPresidenciaAsync(atribuicao);
        else await atribuicao.HabilitarAsync(FuncaoNaBanca.VicePresidencia);
        Guid cadastro = await atribuicao.Cenario.NovoCadastroComAsync(await OutraPessoaAsync(atribuicao.Cenario, "quem.conferia"));

        using HttpResponseMessage pessoas = await new LeituraPelaRotaDeTeste(fixture, atribuicao.Pessoa)
            .ObterAsync(LeituraPelaRotaDeTeste.Designacoes);
        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(cadastro);

        pessoas.StatusCode.Should().Be(HttpStatusCode.OK, await pessoas.Content.ReadAsStringAsync());
        await ConferirPassouAoDestinoAsync(atribuicao, cadastro, resposta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Atribuir_CadastroDeQuemSaiuOuFoiSubstituido_PassaDuranteEDepoisDoEnvio(bool substituido)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture);
        await atribuicao.HabilitarAsync();
        DesignacaoNaBanca dono = await OutraPessoaAsync(atribuicao.Cenario, "quem.conferia");
        // Sem informar o fim, o envio já terminou; o outro cadastro é de uma chamada com o envio aberto.
        Guid depoisDoEnvio = await atribuicao.Cenario.NovoCadastroComAsync(dono);
        Guid duranteOEnvio = await atribuicao.Cenario.NovoCadastroComAsync(dono, DateTimeOffset.UtcNow.AddDays(3));
        await AfastarAsync(atribuicao.Cenario, dono, substituido);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(depoisDoEnvio, duranteOEnvio);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await atribuicao.Cenario.CadastroAsync(depoisDoEnvio)).DesignacaoId.Should().Be(atribuicao.Destino.Id);
        (await atribuicao.Cenario.CadastroAsync(duranteOEnvio)).DesignacaoId.Should().Be(atribuicao.Destino.Id);
    }

    [Fact]
    public async Task Atribuir_CadastroReaberto_PassaAOutraPessoa()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Atribuir_CadastroReaberto_PassaAOutraPessoa));
        object pedido = await PrepararAsync(caso);
        DateTimeOffset concluidaEm = await ConcluirAsync(caso, pedido);
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await ReenviarEReabrirAsync(caso);
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.SobreAsync(new(fixture, caso.Avaliadora.Cenario));
        await atribuicao.HabilitarAsync();

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(caso.Convocado.Cadastro);

        await ConferirPassouAoDestinoAsync(atribuicao, caso.Convocado.Cadastro, resposta);
    }

    [Fact]
    public async Task Atribuir_CadastrosLivresSemEnvioEForaDoPrazo_RecusaCadaUm()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture);
        await atribuicao.HabilitarAsync();
        ConvocadoDaPreAnaliseDeTeste semEnvio = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(atribuicao.Cenario);
        ConvocadoDaPreAnaliseDeTeste foraDoPrazo = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(
            atribuicao.Cenario, prazoEncerrado: true, numero: 2);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(semEnvio.Cadastro, foraDoPrazo.Cadastro);

        await ConferirRecusasAsync(resposta,
            ("avaliacaoIds[1]", "uniplus.selecao.pre_analise.prazo_encerrado"),
            ("avaliacaoIds[0]", "uniplus.selecao.avaliacao.sem_envio"),
            ("avaliacaoIds[1]", "uniplus.selecao.avaliacao.sem_envio"));
        (await atribuicao.Cenario.AtribuicoesAsync(semEnvio.Cadastro, foraDoPrazo.Cadastro)).Should().BeEmpty();
    }

    // A permissão só vale para quem preside a própria banca; presidir a de análise que se liga a ela não serve.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Atribuir_SemPresidirAPreAnalise_RespondeComoProcessoInexistenteNasDuasRotas(bool presideAAnalise)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture);
        if (presideAAnalise) await PresidirAAnaliseAsync(atribuicao.Pessoa);
        else await atribuicao.HabilitarAsync(FuncaoNaBanca.Integrante);
        Guid cadastro = await atribuicao.Cenario.NovoCadastroComAsync(await OutraPessoaAsync(atribuicao.Cenario, "quem.conferia"));

        using HttpResponseMessage pessoas = await new LeituraPelaRotaDeTeste(fixture, atribuicao.Pessoa)
            .ObterAsync(LeituraPelaRotaDeTeste.Designacoes);
        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(cadastro);

        await ConferirProcessoNaoEncontradoAsync(pessoas);
        await ConferirProcessoNaoEncontradoAsync(resposta);
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle();
    }

    [Fact]
    public async Task Atribuir_DestinoDeOutraBanca_Responde422SemAtribuir()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroComAsync(await OutraPessoaAsync(atribuicao.Cenario, "quem.conferia"));
        CenarioDeDesignacaoParaAutorizacao designacoes = atribuicao.Cenario.Designacoes;
        DesignacaoNaBanca daAnalise = await designacoes.DesignarAsync(
            await designacoes.BancaDaEtapaAsync(), new PessoaDaBanca("emissor-do-destino", "pessoa.da.analise"), FuncaoNaBanca.Integrante);

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota,
            new { avaliacaoIds = new[] { cadastro }, designacaoId = daAnalise.Id, justificativa = AtribuicaoPelaRotaDeTeste.Justificativa });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.avaliacao.destino_indisponivel");
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle();
    }

    private static Task<DesignacaoNaBanca> OutraPessoaAsync(CenarioDeCadastrosDaBanca cenario, string conta) =>
        cenario.DesignarAsync(new PessoaDaBanca("emissor-da-banca", conta));

    private static async Task SubstituirAPresidenciaAsync(AtribuicaoPelaRotaDeTeste atribuicao)
    {
        await atribuicao.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo);
        DesignacaoNaBanca presidencia = await atribuicao.Cenario.DesignarAsync(
            new PessoaDaBanca("emissor-da-banca", "quem.preside"), FuncaoNaBanca.Presidencia);
        await atribuicao.Cenario.Designacoes.SubstituirAsync(presidencia, await atribuicao.Pessoa.DesignarAsync(), PeriodoEmCurso());
    }

    private static async Task AfastarAsync(CenarioDeCadastrosDaBanca cenario, DesignacaoNaBanca dono, bool substituido)
    {
        if (substituido)
        {
            await cenario.Designacoes.SubstituirAsync(dono, await OutraPessoaAsync(cenario, "quem.substitui"), PeriodoEmCurso());
            return;
        }

        dono.Revogar(CenarioDeDesignacaoParaAutorizacao.Presidente, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await cenario.Designacoes.Contexto.SaveChangesAsync();
    }

    private static PeriodoDaSubstituicao PeriodoEmCurso() =>
        PeriodoDaSubstituicao.Criar(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

    private static async Task PresidirAAnaliseAsync(AssuncaoPelaRotaDeTeste pessoa)
    {
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo);
        CenarioDeDesignacaoParaAutorizacao designacoes = pessoa.Cenario.Designacoes;
        await designacoes.DesignarAsync(await designacoes.BancaDaEtapaAsync(),
            new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa.Conta), FuncaoNaBanca.Presidencia);
    }

    private static async Task ConferirPassouAoDestinoAsync(AtribuicaoPelaRotaDeTeste atribuicao, Guid cadastro, HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await atribuicao.Cenario.CadastroAsync(cadastro)).DesignacaoId.Should().Be(atribuicao.Destino.Id);
    }

    private static async Task ConferirRecusasAsync(HttpResponseMessage resposta, params (string Campo, string Codigo)[] recusas)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await CorpoAsync(resposta)).GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString()!, erro.GetProperty("code").GetString()!)).Should().Equal(recusas);
    }

    private static async Task ConferirProcessoNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
    }
}
