namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class EncerrarBancaCommandHandlerTests
{
    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.BancaEncerrada],
        [CadastroDaBancaErrorCodes.BancaComPendencias],
        [],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, banca, banca já encerrada e trabalho por fazer")]
    public async Task Encerrar_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Theory(DisplayName = "A recusa diz quantas pessoas esperam o resultado e quantas sessões estão marcadas, e nada é gravado")]
    [InlineData(1, 0, "A banca ainda tem 1 pessoa sem resultado.")]
    [InlineData(12, 0, "A banca ainda tem 12 pessoas sem resultado.")]
    [InlineData(0, 1, "A banca ainda tem 1 sessão marcada.")]
    [InlineData(2, 3, "A banca ainda tem 2 pessoas sem resultado e 3 sessões marcadas.")]
    public async Task Encerrar_ComPendencias_DizQuantas(int pessoas, int sessoes, string mensagem)
    {
        _cenario.DeixarSemResultado(_cenario.Documental, pessoas);
        _cenario.MarcarSessoes(_cenario.Documental, sessoes);

        Result recusa = await _cenario.Encerrar(_cenario.Documental);

        recusa.Error!.Message.Should().Be(mensagem);
        _cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
        _cenario.Processo.Roteiro.Should().NotContain("salva");
    }

    [Theory(DisplayName = "O julgamento sem decisão e o reexame sem conclusão também impedem o encerramento, e nada é gravado")]
    [InlineData(1, 0, "A banca ainda tem 1 julgamento de recurso sem decisão.")]
    [InlineData(4, 0, "A banca ainda tem 4 julgamentos de recurso sem decisão.")]
    [InlineData(0, 1, "A banca ainda tem 1 reexame de recurso sem conclusão.")]
    [InlineData(0, 3, "A banca ainda tem 3 reexames de recurso sem conclusão.")]
    public async Task Encerrar_ComRecursoPorFazer_Recusa(int julgamentos, int reexames, string mensagem)
    {
        _cenario.DeixarSemDecisao(_cenario.Documental, julgamentos);
        _cenario.DeixarSemReexame(_cenario.Documental, reexames);

        Result recusa = await _cenario.Encerrar(_cenario.Documental);

        (recusa.Error!.Code, recusa.Error.Message).Should().Be((CadastroDaBancaErrorCodes.BancaComPendencias, mensagem));
        _cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
        _cenario.Processo.Roteiro.Should().NotContain("salva");
    }

    [Theory(DisplayName = "Uma só recusa diz cada quantidade em separado")]
    [InlineData(2, 1, 0, "A banca ainda tem 2 pessoas sem resultado e 1 julgamento de recurso sem decisão.")]
    [InlineData(1, 2, 3, "A banca ainda tem 1 pessoa sem resultado, 2 julgamentos de recurso sem decisão e 3 reexames de recurso sem conclusão.")]
    public async Task Encerrar_ComVariasPendencias_DizCadaUma(int pessoas, int julgamentos, int reexames, string mensagem)
    {
        _cenario.DeixarSemResultado(_cenario.Documental, pessoas);
        _cenario.DeixarSemDecisao(_cenario.Documental, julgamentos);
        _cenario.DeixarSemReexame(_cenario.Documental, reexames);

        Result recusa = await _cenario.Encerrar(_cenario.Documental);

        recusa.Errors.Should().ContainSingle().Which.Error.Message.Should().Be(mensagem);
    }

    [Fact]
    public async Task Encerrar_ComTodasAsPendencias_RecusaSemGravar()
    {
        _cenario.DeixarSemResultado(_cenario.Documental, 1);
        _cenario.DeixarSemDecisao(_cenario.Documental, 1);
        _cenario.DeixarSemReexame(_cenario.Documental, 1);
        _cenario.MarcarSessoes(_cenario.Documental, 1);
        Result recusa = await _cenario.Encerrar(_cenario.Documental);
        recusa.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(CadastroDaBancaErrorCodes.BancaComPendencias);
        recusa.Error!.Message.Should().Contain("1 pessoa").And.Contain("1 julgamento").And.Contain("1 reexame").And.Contain("1 sessão");
        _cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
        _cenario.Processo.Roteiro.Should().NotContain("salva");
    }

    [Fact(DisplayName = "A banca do edital também se encerra, com quem encerrou e quando, depois de bloqueada")]
    public async Task Encerrar_BancaDoEdital_Grava()
    {
        (await _cenario.Encerrar(_cenario.Documental)).IsSuccess.Should().BeTrue();

        CadastroDaBanca cadastro = _cenario.Processo.Cadastros.Gravados.Should().ContainSingle().Which;
        (cadastro.Id, cadastro.Nome, cadastro.EncerradaEm, cadastro.EncerradaPorContaId)
            .Should().Be((_cenario.Documental, null, CenarioDaFormaDeEncaminhamento.Agora, "conta"));
        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a primeira banca", "lê o cadastro", "inclui o cadastro", "salva");
    }

    [Fact(DisplayName = "Encerrada a banca do edital, a análise continua a aceitar outra banca")]
    public async Task Cadastrar_OrigemEncerrada_Aceita()
    {
        (await _cenario.Encerrar(_cenario.Documental)).IsSuccess.Should().BeTrue();

        (await _cenario.Cadastrar(_cenario.Documental, Validos)).IsSuccess.Should().BeTrue();
    }

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        (Guid encerrada, Guid aberta) = await UmaEncerradaEUmaAbertaComPendenciasAsync();
        List<string[]> recusas =
        [
            await _cenario.SemPermissaoAsync(() => RecusasAsync(_cenario.Encerrar(Guid.CreateVersion7()))),
            await RecusasAsync(_cenario.Encerrar(Guid.CreateVersion7())),
            await RecusasAsync(_cenario.Encerrar(encerrada)),
            await RecusasAsync(_cenario.Encerrar(aberta)),
        ];
        _cenario.DeixarSemResultado(aberta, 0);
        recusas.Add(await RecusasAsync(_cenario.Encerrar(aberta)));
        return recusas;
    }

    private async Task<(Guid Encerrada, Guid Aberta)> UmaEncerradaEUmaAbertaComPendenciasAsync()
    {
        Guid encerrada = await _cenario.CadastradaAsync();
        Guid aberta = await _cenario.CadastradaAsync();
        (await _cenario.Encerrar(encerrada)).IsSuccess.Should().BeTrue();
        _cenario.DeixarSemResultado(encerrada, 2);
        _cenario.DeixarSemResultado(aberta, 2);
        return (encerrada, aberta);
    }
}
