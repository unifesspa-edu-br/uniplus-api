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

using static LeituraPelaRotaDeTeste;

/// <summary>Na banca que decide por votação, quem a compõe lê todos os cadastros pela API, sem assumir nenhum.</summary>
[Collection(CascadingCollection.Name)]
public sealed class LeituraPelaBancaQueVotaEndpointTests(CascadingFixture fixture)
{
    private const string TipoDaLista = "cadastro-da-banca";
    private const string TipoDoAberto = "cadastro-da-banca-aberto";
    private const string TipoDoArquivo = "acesso-arquivo-da-avaliacao";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private static readonly string[] CamposDoItem =
        ["avaliacaoId", "numeroInscricao", "modalidade", "chamada", "situacao", "atribuidaAMim", "votacao"];

    [Theory]
    [InlineData(FuncaoNaBanca.Integrante)]
    [InlineData(FuncaoNaBanca.Presidencia)]
    public async Task Listar_QuemCompoeABanca_VeTodosEmAnaliseSemAtribuicao(FuncaoNaBanca funcao)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await leitura.HabilitarAsync(funcao);
        Guid[] cadastros = [await leitura.Cenario.NovoCadastroAsync(), await leitura.Cenario.NovoCadastroAsync()];

        JsonElement[] itens = [.. (await leitura.CorpoAsync(Lista, TipoDaLista)).EnumerateArray()];

        itens.Select(static item => item.GetProperty("avaliacaoId").GetGuid()).Should().BeEquivalentTo(cadastros);
        itens.Should().AllSatisfy(static item =>
        {
            item.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
            item.GetProperty("atribuidaAMim").GetBoolean().Should().BeFalse();
            Campos(item).Should().Equal(CamposDoItem);
        });
    }

    [Fact]
    public async Task Listar_FiltroDeSituacao_SegueASituacaoDaVotacao()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await leitura.HabilitarAsync();
        await leitura.Cenario.NovoCadastroAsync();

        (await leitura.CorpoAsync($"{Lista}?situacao=EM_ANALISE", TipoDaLista)).GetArrayLength().Should().Be(1);
        (await leitura.CorpoAsync($"{Lista}?situacao=DISPONIVEL", TipoDaLista)).GetArrayLength().Should().Be(0);
        (await leitura.CorpoAsync($"{Lista}?situacao=CONCLUIDA", TipoDaLista)).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Resumir_QuemCompoeABanca_VeAChamadaSemPoderAssumirNemLimite()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await leitura.HabilitarAsync();
        await leitura.Cenario.NovoCadastroAsync();

        JsonElement resumo = await leitura.CorpoAsync(Resumo, "resumo-dos-cadastros-da-banca");

        JsonElement chamada = resumo.GetProperty("chamadas").EnumerateArray().Single();
        chamada.GetProperty("permiteAssumir").GetBoolean().Should().BeFalse();
        chamada.GetProperty("limite").ValueKind.Should().Be(JsonValueKind.Null);
        resumo.GetProperty("minhasEmAnalise").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Abrir_QuemSoAvalia_AbreOCadastroEOArquivoSemAssumir()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarComVotacaoAsync(fixture);
        await cenario.Leitura.HabilitarAsync();
        CadastroComArquivos cadastro = await cenario.NovoAsync(com: null, SituacaoDoArquivoDoCandidato.Verificado);

        JsonElement aberto = await cenario.Leitura.CorpoAsync(Cadastro(cadastro.CadastroId), TipoDoAberto);
        JsonElement acesso = await cenario.Leitura.CorpoAsync(
            ArquivosDoCadastroDeTeste.Caminho(cadastro.CadastroId, cadastro.Arquivos.Single().Id), TipoDoArquivo);

        aberto.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        aberto.TryGetProperty("atribuidaA", out _).Should().BeFalse();
        acesso.TryGetProperty("url", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Ler_SoComAPermissaoDeConduzir_LeNaBancaQueVotaENaoNaDeAtoIndividual()
    {
        await using LeituraPelaRotaDeTeste votacao = await CriarComVotacaoAsync(fixture);
        await SoConduzirAsync(votacao);
        await using LeituraPelaRotaDeTeste individual = await CriarAsync(fixture);
        await SoConduzirAsync(individual);

        (await votacao.CorpoAsync(Cadastro(await votacao.Cenario.NovoCadastroConvocadoAsync()), TipoDoAberto))
            .GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        await ConferirProcessoNaoEncontradoAsync(individual, Cadastro(await individual.Cenario.NovoCadastroConvocadoAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ler_SemDesignacaoOuSuplenteQueNaoSubstitui_RespondeComoProcessoInexistente(bool suplente)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await ConcederAsync(leitura);
        if (suplente) await DesignarSuplenteAsync(leitura);
        Guid cadastro = await leitura.Cenario.NovoCadastroConvocadoAsync();

        foreach (string caminho in new[] { Lista, Resumo, Cadastro(cadastro), ArquivosDoCadastroDeTeste.Caminho(cadastro, Guid.NewGuid()) })
        {
            await ConferirProcessoNaoEncontradoAsync(leitura, caminho);
        }
    }

    [Fact]
    public async Task Ler_SuplenteQueSubstituiOTitular_AbreOCadastro()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await ConcederAsync(leitura);
        DesignacaoNaBanca titular = await leitura.DesignarOutraAsync();
        DesignacaoNaBanca suplente = await DesignarSuplenteAsync(leitura);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        leitura.Cenario.Designacoes.Contexto.Add(SubstituicaoNaBanca.Criar(titular.BancaId, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(agora.AddDays(-1), agora.AddDays(1)), new PessoaDaBanca("emissor-de-teste", "autora-da-substituicao"),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), agora.AddDays(-2)));
        await leitura.Cenario.Designacoes.Contexto.SaveChangesAsync();

        JsonElement aberto = await leitura.CorpoAsync(Cadastro(await leitura.Cenario.NovoCadastroConvocadoAsync()), TipoDoAberto);

        aberto.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
    }

    [Fact]
    public async Task Assumir_NaBancaQueVota_RespondeComoProcessoInexistente()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        Guid cadastro = await leitura.Cenario.NovoCadastroAsync();

        using HttpResponseMessage assuncao = await leitura.Pessoa.AssumirAsync(leitura.Pessoa.Rota(cadastro));

        await ConferirAsync(assuncao, HttpStatusCode.NotFound, ProcessoNaoEncontrado);
        await ConferirProcessoNaoEncontradoAsync(leitura, Designacoes);
    }

    [Fact]
    public async Task Capacidades_QuemCompoeABancaQueVota_TrazABancaEOModo()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarComVotacaoAsync(fixture);
        await leitura.HabilitarAsync();

        using HttpResponseMessage resposta = await leitura.EnviarAsync(
            $"/api/selecao/processos-seletivos/{leitura.Cenario.ProcessoId}/capacidades-na-banca");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement banca = (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("bancasDeAvaliacao").EnumerateArray().Single();
        banca.GetProperty("bancaId").GetGuid().Should().Be(leitura.Cenario.Banca.BancaId);
        banca.GetProperty("modoDeDeliberacao").GetString().Should().Be("COLEGIADA_COM_VOTACAO");
    }

    private static Task ConcederAsync(LeituraPelaRotaDeTeste leitura) =>
        leitura.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo);

    private static async Task SoConduzirAsync(LeituraPelaRotaDeTeste leitura)
    {
        await leitura.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo);
        await leitura.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
    }

    private static Task<DesignacaoNaBanca> DesignarSuplenteAsync(LeituraPelaRotaDeTeste leitura) => leitura.Cenario.DesignarAsync(
        new PessoaDaBanca(TestAuthHandler.DefaultIssuer, leitura.Pessoa.Conta), titularidade: TitularidadeNaBanca.Suplente);

    private static async Task ConferirProcessoNaoEncontradoAsync(LeituraPelaRotaDeTeste leitura, string caminho)
    {
        using HttpResponseMessage resposta = await leitura.ObterAsync(caminho);

        await ConferirAsync(resposta, HttpStatusCode.NotFound, ProcessoNaoEncontrado);
    }

    private static async Task ConferirAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string codigo)
    {
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        resposta.StatusCode.Should().Be(esperado, corpo.ToString());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
    }
}
