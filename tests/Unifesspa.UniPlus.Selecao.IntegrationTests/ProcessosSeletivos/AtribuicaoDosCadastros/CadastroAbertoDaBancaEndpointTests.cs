namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CadastroAbertoDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "cadastro-da-banca-aberto";
    private static readonly string[] CamposDeQuemAvalia =
        ["avaliacaoId", "numeroInscricao", "modalidade", "chamada", "situacao", "atribuidaAMim", "atribuidaA", "reservado", "reservadoAMim", "motivosDeDecisao", "itensDeConferencia", "itens", "dadosDeclarados",
            "dadosCalculados", "podeRevelarCpf", "podeRegistrarParecer", "impedimentosDoParecer"];

    [Fact]
    public async Task Abrir_CadastroQueEstaComAPessoa_TrazSoOsCamposDoContrato()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        Guid cadastro = await leitura.Cenario.NovoCadastroConvocadoAsync(await leitura.HabilitarAsync());

        JsonElement aberto = await leitura.CorpoAsync(Cadastro(cadastro), Tipo);

        Campos(aberto).Should().BeEquivalentTo(CamposDeQuemAvalia);
        aberto.GetProperty("avaliacaoId").GetGuid().Should().Be(cadastro);
        aberto.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        aberto.GetProperty("chamada").GetProperty("numero").GetInt32().Should().Be(EncaminhamentosDeTeste.NumeroDaChamadaDeTeste.Valor);
        aberto.GetProperty("motivosDeDecisao").GetArrayLength().Should().Be(0);
        aberto.GetProperty("itensDeConferencia").GetArrayLength().Should().Be(0);
        aberto.GetProperty("dadosDeclarados").GetArrayLength().Should().Be(0);
        // O público da etapa cita a modalidade em que a pessoa concorre, que o sistema calcula.
        CodigosDosCalculados(aberto).Should().Equal("MODALIDADE");
    }

    [Fact(DisplayName = "O cadastro aberto traz a resposta que a exigência da etapa cita, e não traz nem indica a que ela não cita")]
    public async Task Abrir_CadastroComRespostas_TrazSoOQueAEtapaAnalisa()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarAsync(fixture, DeQuemEEstrangeiro());
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.ResponderAsync(cadastro, "NACIONALIDADE", "ESTRANGEIRO");
        await cenario.ResponderAsync(cadastro, "ESTADO_CIVIL", "SOLTEIRO");

        JsonElement declarados = (await cenario.Leitura.CorpoAsync(Cadastro(cadastro.CadastroId), Tipo)).GetProperty("dadosDeclarados");

        JsonElement secao = declarados.EnumerateArray().Should().ContainSingle().Subject;
        secao.GetProperty("formularioCodigo").GetString().Should().Be("INSCRICAO");
        JsonElement dado = secao.GetProperty("itens").EnumerateArray().Should().ContainSingle().Subject;
        Campos(dado).Should().BeEquivalentTo("dadoCodigo", "rotulo", "descricao", "tipo", "componente", "semAcesso", "valor");
        dado.GetProperty("dadoCodigo").GetString().Should().Be("NACIONALIDADE");
        dado.GetProperty("valor").GetProperty("codigo").GetString().Should().Be("ESTRANGEIRO");
        declarados.GetRawText().Should().NotContain("ESTADO_CIVIL").And.NotContain("SOLTEIRO");
    }

    [Fact(DisplayName = "Na análise documental, o cadastro aberto traz a resposta que dispensou o documento, com o documento dela")]
    public async Task Abrir_DocumentoDispensadoPorResposta_TrazARespostaEODocumento()
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarNaAnaliseDocumentalAsync(fixture, DeQuemEEstrangeiro());
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync());
        await cenario.ResponderAsync(cadastro, "NACIONALIDADE", "NATO");

        JsonElement aberto = await cenario.Leitura.CorpoAsync(Cadastro(cadastro.CadastroId), Tipo);

        JsonElement linha = aberto.GetProperty("respostasQueDispensaram").EnumerateArray().Should().ContainSingle().Subject;
        Campos(linha).Should().BeEquivalentTo("resposta", "documentos");
        JsonElement resposta = linha.GetProperty("resposta");
        (resposta.GetProperty("dadoCodigo").GetString(), resposta.GetProperty("valor").GetProperty("codigo").GetString())
            .Should().Be(("NACIONALIDADE", "NATO"));
        JsonElement documento = linha.GetProperty("documentos").EnumerateArray().Should().ContainSingle().Subject;
        (documento.GetProperty("exigencia").GetProperty("nome").GetString(), documento.GetProperty("outraRespostaTambemDispensou").GetBoolean())
            .Should().Be(("Laudo médico", false));
    }

    [Fact]
    public async Task Abrir_BancaComItensDeConferencia_TrazOsDaVersaoDaChamadaNaOrdemDoEdital()
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), diasDeVigencia: 3650, declararNoProcesso: DeclararItens);
        await using LeituraPelaRotaDeTeste leitura = new(fixture,
            new AssuncaoPelaRotaDeTeste(fixture, new CenarioDeCadastrosDaBanca(designacoes, await designacoes.BancaDaEtapaAsync())));
        Guid cadastro = await leitura.Cenario.NovoCadastroConvocadoAsync(await leitura.HabilitarAsync());

        JsonElement aberto = await leitura.CorpoAsync(Cadastro(cadastro), Tipo);

        aberto.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => (item.GetProperty("chave").GetString(), item.GetProperty("texto").GetString()))
            .Should().Equal(("legibilidade", "Documento legível"), ("assinatura", "Assinatura presente"));
    }

    [Theory]
    [InlineData("disponivel")]
    [InlineData("de outra pessoa")]
    [InlineData("de outra banca")]
    [InlineData("inexistente")]
    public async Task Abrir_CadastroQueNaoEstaComQuemAvalia_RespondeOMesmoNaoEncontrado(string qual)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();

        using HttpResponseMessage resposta = await leitura.ObterAsync(Cadastro(await CadastroAsync(leitura, qual)));

        await ConferirNaoEncontradoAsync(resposta);
    }

    [Theory]
    [InlineData("disponivel")]
    [InlineData("de outra pessoa")]
    public async Task Abrir_QualquerCadastroDaBanca_QuemConduzAbre(string qual)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        Guid cadastro = await CadastroAsync(leitura, qual);

        JsonElement aberto = await leitura.CorpoAsync(Cadastro(cadastro), Tipo);

        aberto.GetProperty("avaliacaoId").GetGuid().Should().Be(cadastro);
        aberto.TryGetProperty("atribuidaA", out _).Should().Be(qual == "de outra pessoa");
    }

    [Fact]
    public async Task Abrir_CadastroDeOutraBanca_QuemConduzTambemNaoEncontra()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);

        using HttpResponseMessage resposta = await leitura.ObterAsync(Cadastro(await CadastroAsync(leitura, "de outra banca")));

        await ConferirNaoEncontradoAsync(resposta);
    }

    private static async Task ConferirNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.avaliacao.nao_encontrada");
    }

    private static async Task<Guid> CadastroAsync(LeituraPelaRotaDeTeste leitura, string qual) => qual switch
    {
        "disponivel" => await leitura.Cenario.NovoCadastroConvocadoAsync(),
        "de outra pessoa" => await leitura.Cenario.NovoCadastroConvocadoAsync(await leitura.DesignarOutraAsync()),
        "de outra banca" => (await EncaminhamentosDeTeste.GravarUmAsync(leitura.Cenario.Designacoes)).Id,
        _ => Guid.NewGuid(),
    };

    private static CondicaoGatilho DeQuemEEstrangeiro() =>
        CondicaoGatilho.Criar(0, "NACIONALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("ESTRANGEIRO")).Value!;

    private static void DeclararItens(ProcessoSeletivo processo)
    {
        ChaveLocal banca = processo.Etapas.Single().Bancas.Single().Chave;
        ConferenciaDaBancaDeclarada conferencia = new(banca, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())],
            [Item("legibilidade", "Documento legível", 1), Item("assinatura", "Assinatura presente", 2)]);
        processo.DefinirEtapas([.. processo.Etapas], new([conferencia])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    private static ItemDeConferencia Item(string chave, string texto, int posicao) => ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value, texto, posicao);

    private static IEnumerable<string?> CodigosDosCalculados(JsonElement aberto) =>
        aberto.GetProperty("dadosCalculados").EnumerateArray().SelectMany(static daPessoa => daPessoa.GetProperty("itens").EnumerateArray())
            .Select(static item => item.GetProperty("dadoCodigo").GetString());
}
