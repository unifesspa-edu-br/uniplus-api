namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AcessoALeituraDosCadastrosEndpointTests(CascadingFixture fixture)
{
    private const string Aberto = "aberto";
    private const string Arquivo = "arquivo";
    private static readonly string[] CamposDoTexto = ["type", "title", "detail", "code"];

    public static TheoryData<string> Rotas => new() { Lista, Resumo, Designacoes, Aberto };

    /// <summary>As mesmas rotas e a do arquivo, para as recusas que se decidem antes de procurar o arquivo.</summary>
    public static TheoryData<string> RotasQueRecusam => new() { Lista, Resumo, Designacoes, Aberto, Arquivo };

    [Theory]
    [MemberData(nameof(Rotas))]
    public async Task Ler_ComAsPermissoesDoPerfilDaInstalacao_Responde200AQuemConduz(string rota)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados"));
        await leitura.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);

        using HttpResponseMessage resposta = await leitura.ObterAsync(await CaminhoAsync(leitura, rota));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "Quando a etapa declara a unidade que cuida das bancas, quem tem a permissão nela lê os cadastros, e quem a tem na da fase não")]
    [MemberData(nameof(Rotas))]
    public async Task Ler_EtapaComUnidadeDeclarada_SoNaUnidadeDeclarada(string rota)
    {
        await using LeituraPelaRotaDeTeste daFase = await ComUnidadeDeclaradaAsync(UnidadesDeTeste.Ceps);
        await using LeituraPelaRotaDeTeste declarada = await ComUnidadeDeclaradaAsync(UnidadesDeTeste.Cga);

        await ConferirProcessoNaoEncontradoAsync(daFase, daFase.Rota(await CaminhoAsync(daFase, rota)));
        using HttpResponseMessage resposta = await declarada.ObterAsync(await CaminhoAsync(declarada, rota));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    // A fase é do CEPS e a etapa declara a CGA; quem lê preside a banca e tem as permissões só na unidade dada.
    private async Task<LeituraPelaRotaDeTeste> ComUnidadeDeclaradaAsync(UnidadeResponsavelSnapshot daPessoa)
    {
        LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, leitura.Pessoa.Conta, daPessoa.OrigemId,
            [.. PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados")]);
        await leitura.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        await ProcessoComUnidadeDasBancas.DeclararUnidadeDasBancasAsync(leitura.Cenario.Designacoes.Contexto, leitura.Cenario.ProcessoId, UnidadesDeTeste.Cga);
        return leitura;
    }

    [Theory]
    [MemberData(nameof(RotasQueRecusam))]
    public async Task Ler_SemIdentidade_Responde401(string rota)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);

        using HttpResponseMessage resposta = await leitura.EnviarAsync(leitura.Rota(await CaminhoAsync(leitura, rota)), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(RotasQueRecusam))]
    public async Task Ler_SoComPermissaoOuSoComDesignacao_RespondeComoProcessoInexistente(string rota)
    {
        await using LeituraPelaRotaDeTeste semDesignacao = await CriarAsync(fixture);
        await semDesignacao.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo("Análise dos convocados"));
        await using LeituraPelaRotaDeTeste semPermissao = await CriarAsync(fixture);
        await semPermissao.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);

        await ConferirProcessoNaoEncontradoAsync(semDesignacao, semDesignacao.Rota(await CaminhoAsync(semDesignacao, rota)));
        await ConferirProcessoNaoEncontradoAsync(semPermissao, semPermissao.Rota(await CaminhoAsync(semPermissao, rota)));
    }

    [Fact]
    public async Task ListarDesignacoes_QuemSoAvalia_RespondeComoProcessoInexistente()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();

        await ConferirProcessoNaoEncontradoAsync(leitura, leitura.Rota(Designacoes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_SemAPermissaoDeConsultarAAvaliacao_RespondeComoCadastroInexistente(bool oArquivo)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        Guid cadastro = await leitura.Cenario.NovoCadastroComAsync(await leitura.Pessoa.DesignarAsync());

        Func<Guid, string> caminho = oArquivo ? static qual => ArquivosDoCadastroDeTeste.Caminho(qual, Guid.NewGuid()) : Cadastro;
        using HttpResponseMessage resposta = await leitura.EnviarAsync(leitura.Rota(caminho(cadastro)));
        using HttpResponseMessage inexistente = await leitura.EnviarAsync(leitura.Rota(caminho(Guid.NewGuid())));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta))
            .Should().Equal(TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(inexistente)));
    }

    [Theory]
    [InlineData("processo")]
    [InlineData("fase")]
    [InlineData("etapa")]
    [InlineData("banca")]
    [InlineData("banca da fase")]
    public async Task Listar_LugarInexistente_RespondeComoProcessoInexistente(string ausente)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);

        await ConferirProcessoNaoEncontradoAsync(leitura, RotaSem(ausente, leitura.Cenario));
    }

    [Theory]
    [MemberData(nameof(RotasQueRecusam))]
    public async Task Ler_PessoaInscritaNoProcesso_Responde403(string rota)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        string caminho = await CaminhoAsync(leitura, rota);
        await leitura.InscreverPessoaAsync();

        using HttpResponseMessage resposta = await leitura.ObterAsync(caminho);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
    }

    private static async Task<string> CaminhoAsync(LeituraPelaRotaDeTeste leitura, string rota) => rota switch
    {
        Aberto => Cadastro(await leitura.Cenario.NovoCadastroConvocadoAsync()),
        Arquivo => ArquivosDoCadastroDeTeste.Caminho(await leitura.Cenario.NovoCadastroConvocadoAsync(), Guid.NewGuid()),
        _ => rota,
    };

    private static string RotaSem(string ausente, CenarioDeCadastrosDaBanca cenario) => RotaDe(
        ausente == "processo" ? Guid.NewGuid() : cenario.ProcessoId,
        ausente == "fase" ? Guid.NewGuid() : cenario.Banca.FaseId,
        ausente == "etapa" ? Guid.NewGuid() : cenario.Banca.EtapaId!.Value,
        ausente switch { "banca" => Guid.NewGuid(), "banca da fase" => cenario.Designacoes.Banca.BancaId, _ => cenario.Banca.BancaId },
        Lista);

    // Compara com a resposta do processo que não existe, para que nada na recusa diga a quem não tem acesso que a banca existe.
    private static async Task ConferirProcessoNaoEncontradoAsync(LeituraPelaRotaDeTeste leitura, string rota)
    {
        using HttpResponseMessage resposta = await leitura.EnviarAsync(rota);
        using HttpResponseMessage inexistente = await leitura.EnviarAsync(RotaSem("processo", leitura.Cenario));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta))
            .Should().Equal(TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(inexistente)));
    }

    private static string?[] TextoDaRecusa(JsonElement corpo) => [.. CamposDoTexto.Select(campo => corpo.GetProperty(campo).GetString())];
}
