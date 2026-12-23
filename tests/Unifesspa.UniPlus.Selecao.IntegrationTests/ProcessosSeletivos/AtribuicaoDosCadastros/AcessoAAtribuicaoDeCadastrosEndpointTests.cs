namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AssuncaoPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class AcessoAAtribuicaoDeCadastrosEndpointTests(CascadingFixture fixture)
{
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string PerfilDeQuemConduz = "Análise dos convocados";
    private static readonly string[] CamposDoTexto = ["type", "title", "detail", "code"];

    [Fact]
    public async Task Atribuir_PresidenciaComAsPermissoesDoPerfilDaInstalacao_AtribuiOCadastro()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDeQuemConduz));
        await atribuicao.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(await atribuicao.Cenario.NovoCadastroAsync());

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Atribuir_IntegranteComAsPermissoesDoPerfilDaInstalacao_RespondeComoProcessoInexistente()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.Pessoa.ConcederAsync(PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDeQuemConduz));
        await atribuicao.Pessoa.DesignarAsync();

        await ConferirProcessoNaoEncontradoSemAtribuirAsync(atribuicao);
    }

    [Fact]
    public async Task Atribuir_SemIdentidade_Responde401()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(atribuicao.Rota, atribuicao.Corpo(Guid.NewGuid()), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_SoComPresidenciaOuSoComPermissao_RespondeComoProcessoInexistente(bool designada)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        if (designada)
            await atribuicao.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);
        else
            await atribuicao.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo);

        await ConferirProcessoNaoEncontradoSemAtribuirAsync(atribuicao);
    }

    [Theory]
    [InlineData("processo")]
    [InlineData("fase")]
    [InlineData("etapa")]
    [InlineData("banca")]
    [InlineData("banca da fase")]
    public async Task Atribuir_LugarInexistente_RespondeComoProcessoInexistente(string ausente)
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();

        await ConferirProcessoNaoEncontradoAsync(atribuicao, RotaSem(ausente, atribuicao.Cenario), atribuicao.Corpo(Guid.NewGuid()));
    }

    [Fact]
    public async Task Atribuir_SemAcessoEComCorpoInvalido_RecusaOAcessoAntesDoCorpo()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);

        await ConferirProcessoNaoEncontradoAsync(atribuicao, atribuicao.Rota, new { avaliacaoIds = "ilegivel" });
    }

    [Fact]
    public async Task Atribuir_PessoaInscritaNoProcesso_Responde403()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();
        await InscreverAsync(atribuicao.Cenario, TestAuthHandler.DefaultIssuer, atribuicao.Pessoa.Conta);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_DestinoInscritoNoProcesso_Responde422SemAtribuir()
    {
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.CriarAsync(fixture);
        await atribuicao.HabilitarAsync();
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();
        await InscreverAsync(atribuicao.Cenario, atribuicao.Destino.Pessoa.Emissor, atribuicao.Destino.Pessoa.ContaId);

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.banca.impedida_por_inscricao_no_processo");
        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    private static async Task InscreverAsync(CenarioDeCadastrosDaBanca cenario, string emissor, string conta)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, DateTimeOffset.UtcNow);
        inscricao.EmissorToken = emissor;
        inscricao.ContaId = conta;
        cenario.Designacoes.Contexto.Add(inscricao);
        await cenario.Designacoes.Contexto.SaveChangesAsync();
    }

    private static string RotaSem(string ausente, CenarioDeCadastrosDaBanca cenario) => AtribuicaoPelaRotaDeTeste.RotaDe(
        ausente == "processo" ? Guid.NewGuid() : cenario.ProcessoId,
        ausente == "fase" ? Guid.NewGuid() : cenario.Banca.FaseId,
        ausente == "etapa" ? Guid.NewGuid() : cenario.Banca.EtapaId!.Value,
        ausente switch { "banca" => Guid.NewGuid(), "banca da fase" => cenario.Designacoes.Banca.BancaId, _ => cenario.Banca.BancaId });

    private static async Task ConferirProcessoNaoEncontradoSemAtribuirAsync(AtribuicaoPelaRotaDeTeste atribuicao)
    {
        Guid cadastro = await atribuicao.Cenario.NovoCadastroAsync();

        await ConferirProcessoNaoEncontradoAsync(atribuicao, atribuicao.Rota, atribuicao.Corpo(cadastro));

        (await atribuicao.Cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    // Compara com a resposta do processo que não existe, para que nada na recusa diga a quem não tem acesso que a banca existe.
    private static async Task ConferirProcessoNaoEncontradoAsync(AtribuicaoPelaRotaDeTeste atribuicao, string rota, object corpoDoPedido)
    {
        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(rota, corpoDoPedido);
        using HttpResponseMessage inexistente = await atribuicao.Pessoa.EnviarAsync(RotaSem("processo", atribuicao.Cenario), corpoDoPedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        JsonElement corpo = await CorpoAsync(resposta);
        corpo.GetProperty("code").GetString().Should().Be(ProcessoNaoEncontrado);
        TextoDaRecusa(corpo).Should().Equal(TextoDaRecusa(await CorpoAsync(inexistente)));
    }

    private static string?[] TextoDaRecusa(JsonElement corpo) =>
        [.. CamposDoTexto.Select(campo => corpo.GetProperty(campo).GetString())];
}
