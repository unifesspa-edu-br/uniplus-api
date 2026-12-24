namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class DefinirDuracaoDaEntrevistaCommandHandlerTests
{
    private static readonly string Invalida = $"duracaoEmMinutos: {CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida}";

    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.RevisaoNaoInformada],
        [CadastroDaBancaErrorCodes.Desatualizado],
        [CadastroDaBancaErrorCodes.AnaliseSemEntrevista, Invalida],
        [Invalida],
        [],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, análise, revisão e, juntas, a análise sem entrevista e a duração inválida")]
    public async Task Definir_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Cada mudança registra quem a fez e avança a revisão; repetir a duração não registra de novo")]
    public async Task Definir_RegistraSoAsMudancas()
    {
        RevisaoDoRegistro primeira = (await DefinirAsync(20, "\"0\"")).Value!;
        RevisaoDoRegistro repetida = (await DefinirAsync(20, primeira.ETag)).Value!;
        RevisaoDoRegistro segunda = (await DefinirAsync(30, repetida.ETag)).Value!;

        new[] { primeira, repetida, segunda }.Select(static revisao => revisao.ETag).Should().Equal("\"1\"", "\"1\"", "\"2\"");
        _cenario.Processo.Duracoes.Definicoes.Select(static definicao => (definicao.Numero, definicao.Minutos, definicao.BancaId, definicao.DefinidaPorNome, definicao.DefinidaEm))
            .Should().Equal(
                (1, 20, _cenario.Hetero, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora),
                (2, 30, _cenario.Hetero, "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora));
    }

    [Fact(DisplayName = "A banca é bloqueada antes de ler a duração em vigor")]
    public async Task Definir_BloqueiaAntesDeLer()
    {
        (await DefinirAsync(20, "\"0\"")).IsSuccess.Should().BeTrue();

        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a banca", "lê a duração", "inclui a duração", "salva");
    }

    private Task<Result<RevisaoDoRegistro>> DefinirAsync(int minutos, string etag) =>
        _cenario.DefinirDuracao(_cenario.Hetero, minutos, Lida(etag), _cenario.Etapa);

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        return
        [
            await _cenario.SemPermissaoAsync(() => RecusasAsync(_cenario.DefinirDuracao(_cenario.SegundaDocumental, 0, PrecondicaoIfMatch.Ausente))),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.SegundaDocumental, 0, PrecondicaoIfMatch.Ausente)),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.Documental, 0, PrecondicaoIfMatch.Curinga)),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.Documental, 0, Lida("\"1\""))),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.Documental, 0, Lida("\"0\""))),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.Hetero, null, Lida("\"0\""), _cenario.Etapa)),
            await RecusasAsync(_cenario.DefinirDuracao(_cenario.Hetero, 20, Lida("\"0\""), _cenario.Etapa)),
        ];
    }
}
