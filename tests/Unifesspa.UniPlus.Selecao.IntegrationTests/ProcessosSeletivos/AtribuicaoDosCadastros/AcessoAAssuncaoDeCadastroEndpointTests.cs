namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class AcessoAAssuncaoDeCadastroEndpointTests(CascadingFixture fixture)
{
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string PerfilDeQuemAvalia = "Análise dos convocados";
    private static readonly string[] CamposDoTexto = ["type", "title", "detail", "code"];

    [Fact]
    public async Task Assumir_ComAsPermissoesDoPerfilDaInstalacao_AssumeOCadastro()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture);
        await pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDeQuemAvalia));
        await pessoa.DesignarAsync();

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(await pessoa.Cenario.NovoCadastroAsync()));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Assumir_SemIdentidade_Responde401()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(Guid.NewGuid()), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assumir_SoComDesignacaoOuSoComPermissao_RespondeComoProcessoInexistente(bool designada)
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture);
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();
        if (designada)
            await pessoa.DesignarAsync();
        else
            await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);

        await ConferirProcessoNaoEncontradoAsync(pessoa, pessoa.Rota(cadastro));

        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("processo")]
    [InlineData("fase")]
    [InlineData("etapa")]
    [InlineData("banca")]
    [InlineData("banca da fase")]
    public async Task Assumir_LugarInexistente_RespondeComoProcessoInexistente(string ausente)
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();

        await ConferirProcessoNaoEncontradoAsync(pessoa, RotaSem(ausente, pessoa.Cenario, cadastro));
    }

    [Fact]
    public async Task Assumir_PessoaInscritaNoProcesso_Responde403()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture);
        await pessoa.HabilitarPessoaAsync();
        Guid cadastro = await pessoa.Cenario.NovoCadastroAsync();
        await InscreverAsync(pessoa);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
        (await pessoa.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    private static async Task InscreverAsync(AssuncaoPelaRotaDeTeste pessoa)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(pessoa.Cenario.ProcessoId, DateTimeOffset.UtcNow);
        inscricao.EmissorToken = TestAuthHandler.DefaultIssuer;
        inscricao.ContaId = pessoa.Conta;
        pessoa.Cenario.Designacoes.Contexto.Add(inscricao);
        await pessoa.Cenario.Designacoes.Contexto.SaveChangesAsync();
    }

    private static string RotaSem(string ausente, CenarioDeCadastrosDaBanca cenario, Guid cadastro) => AssuncaoPelaRotaDeTeste.Rota(
        ausente == "processo" ? Guid.NewGuid() : cenario.ProcessoId,
        ausente == "fase" ? Guid.NewGuid() : cenario.Banca.FaseId,
        ausente == "etapa" ? Guid.NewGuid() : cenario.Banca.EtapaId!.Value,
        ausente switch { "banca" => Guid.NewGuid(), "banca da fase" => cenario.Designacoes.Banca.BancaId, _ => cenario.Banca.BancaId },
        cadastro);

    // Compara com a resposta do processo que não existe, para que nada na recusa diga a quem não tem acesso que o cadastro existe.
    private static async Task ConferirProcessoNaoEncontradoAsync(AssuncaoPelaRotaDeTeste pessoa, string rota)
    {
        using HttpResponseMessage resposta = await pessoa.AssumirAsync(rota);
        using HttpResponseMessage inexistente = await pessoa.AssumirAsync(RotaSem("processo", pessoa.Cenario, Guid.NewGuid()));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be(ProcessoNaoEncontrado);
        TextoDaRecusa(corpo).Should().Equal(TextoDaRecusa(await AssuncaoPelaRotaDeTeste.CorpoAsync(inexistente)));
    }

    private static string?[] TextoDaRecusa(JsonElement corpo) =>
        [.. CamposDoTexto.Select(campo => corpo.GetProperty(campo).GetString())];
}
