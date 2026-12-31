namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class DefinirParametrosDaEntrevistaCommandHandlerTests
{
    private static readonly string DuracaoInvalida = $"duracaoEmMinutos: {CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida}";
    private static readonly string DaPessoaCandidataInvalida =
        $"toleranciaDeAtrasoDaPessoaCandidataEmMinutos: {CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida}";
    private static readonly string DaBancaInvalida = $"toleranciaDeAtrasoDaBancaEmMinutos: {CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida}";
    private static readonly string AntecedenciaInvalida =
        $"antecedenciaMinimaDeAvisoEmHoras: {CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida}";

    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.RevisaoNaoInformada],
        [CadastroDaBancaErrorCodes.Desatualizado],
        [CadastroDaBancaErrorCodes.AnaliseSemEntrevista, DuracaoInvalida, DaPessoaCandidataInvalida, DaBancaInvalida, AntecedenciaInvalida],
        [DuracaoInvalida, DaPessoaCandidataInvalida, DaBancaInvalida, AntecedenciaInvalida],
        [],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, análise, revisão e, juntas, a análise sem entrevista e cada parâmetro inválido")]
    public async Task Definir_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Cada mudança registra quem a fez e avança a revisão; repetir os parâmetros não registra de novo")]
    public async Task Definir_RegistraSoAsMudancas()
    {
        RevisaoDoRegistro primeira = (await DefinirAsync(20, "\"0\"")).Value!;
        RevisaoDoRegistro repetida = (await DefinirAsync(20, primeira.ETag)).Value!;
        RevisaoDoRegistro segunda = (await DefinirAsync(30, repetida.ETag)).Value!;

        new[] { primeira, repetida, segunda }.Select(static revisao => revisao.ETag).Should().Equal("\"1\"", "\"1\"", "\"2\"");
        _cenario.Processo.ParametrosDasEntrevistas.Definicoes
            .Select(static definicao => (definicao.Numero, definicao.DuracaoEmMinutos, definicao.BancaId, definicao.DefinidaPorNome, definicao.DefinidaEm))
            .Should().Equal(
                (1, 20, _cenario.Hetero, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora),
                (2, 30, _cenario.Hetero, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora));
    }

    [Fact(DisplayName = "Mudar só uma das tolerâncias ou só a antecedência registra, zero vale, e o que não é informado se apaga")]
    public async Task Definir_SubstituiOsParametros()
    {
        (await DefinirAsync(20, "\"0\"")).IsSuccess.Should().BeTrue();
        (await DefinirAsync(20, "\"1\"", daPessoaCandidata: 0)).IsSuccess.Should().BeTrue();
        (await DefinirAsync(20, "\"2\"", daPessoaCandidata: 0, daBanca: 0)).IsSuccess.Should().BeTrue();
        (await DefinirAsync(20, "\"3\"", daPessoaCandidata: 0, daBanca: 0, antecedencia: 0)).IsSuccess.Should().BeTrue();
        (await DefinirAsync(20, "\"4\"")).IsSuccess.Should().BeTrue();

        _cenario.Processo.ParametrosDasEntrevistas.Definicoes
            .Select(static definicao => (definicao.DuracaoEmMinutos, definicao.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos,
                definicao.ToleranciaDeAtrasoDaBancaEmMinutos, definicao.AntecedenciaMinimaDeAvisoEmHoras))
            .Should().Equal((20, null, null, null), (20, 0, null, null), (20, 0, 0, null), (20, 0, 0, 0), (20, null, null, null));
    }

    [Fact(DisplayName = "Desligar a gravação registra autoria e instante; repetir não registra, e o valor nulo apaga a escolha")]
    public async Task Definir_EscolhaDaGravacao_RegistraSomenteMudancas()
    {
        (await DefinirEscolhaAsync(false, "\"0\"")).IsSuccess.Should().BeTrue();
        (await DefinirEscolhaAsync(false, "\"1\"")).Value!.ETag.Should().Be("\"1\"");
        (await DefinirEscolhaAsync(null, "\"1\"")).Value!.ETag.Should().Be("\"2\"");

        _cenario.Processo.ParametrosDasEntrevistas.Definicoes
            .Select(static definicao => (definicao.Numero, definicao.DiscussaoGravada, definicao.DefinidaPorNome, definicao.DefinidaEm))
            .Should().Equal((1, false, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora),
                (2, null, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora));
    }

    private Task<Result<RevisaoDoRegistro>> DefinirEscolhaAsync(bool? escolha, string etag) =>
        _cenario.DefinirParametros(new DefinirParametrosDaEntrevistaCommand(
            new(_cenario.Processo.ProcessoId, _cenario.Processo.FaseId, _cenario.Etapa, _cenario.Hetero), 20, null, null, null, escolha, Lida(etag)));

    [Fact(DisplayName = "A banca é bloqueada antes de ler os parâmetros em vigor")]
    public async Task Definir_BloqueiaAntesDeLer()
    {
        (await DefinirAsync(20, "\"0\"")).IsSuccess.Should().BeTrue();

        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a banca", "lê os parâmetros", "inclui os parâmetros", "salva");
    }

    private Task<Result<RevisaoDoRegistro>> DefinirAsync(
        int duracao, string etag, int? daPessoaCandidata = null, int? daBanca = null, int? antecedencia = null) =>
        _cenario.DefinirParametros(_cenario.Hetero, duracao, Lida(etag), _cenario.Etapa, daPessoaCandidata, daBanca, antecedencia);

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        return
        [
            await _cenario.SemPermissaoAsync(() => RecusasAsync(Invalidos(_cenario.SegundaDocumental, PrecondicaoIfMatch.Ausente))),
            await RecusasAsync(Invalidos(_cenario.SegundaDocumental, PrecondicaoIfMatch.Ausente)),
            await RecusasAsync(Invalidos(_cenario.Documental, PrecondicaoIfMatch.Curinga)),
            await RecusasAsync(Invalidos(_cenario.Documental, Lida("\"1\""))),
            await RecusasAsync(Invalidos(_cenario.Documental, Lida("\"0\""))),
            await RecusasAsync(_cenario.DefinirParametros(_cenario.Hetero, null, Lida("\"0\""), _cenario.Etapa, -1, -1, -1)),
            await RecusasAsync(_cenario.DefinirParametros(_cenario.Hetero, 20, Lida("\"0\""), _cenario.Etapa)),
        ];
    }

    private Task<Result<RevisaoDoRegistro>> Invalidos(Guid banca, PrecondicaoIfMatch lida) =>
        _cenario.DefinirParametros(banca, 0, lida, daPessoaCandidata: -1, daBanca: -1, antecedencia: -1);
}
