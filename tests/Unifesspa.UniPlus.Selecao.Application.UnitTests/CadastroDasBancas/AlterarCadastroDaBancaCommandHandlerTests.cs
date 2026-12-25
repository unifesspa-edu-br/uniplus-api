namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class AlterarCadastroDaBancaCommandHandlerTests
{
    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.RevisaoNaoInformada],
        [CadastroDaBancaErrorCodes.Desatualizado],
        [CadastroDaBancaErrorCodes.BancaEncerrada],
        [.. RecusasDosInvalidos],
        [],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, banca, revisão, banca encerrada e, juntas, o nome, o local e os períodos")]
    public async Task Alterar_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "A banca do edital também muda: a primeira mudança informa a revisão zero, e a seguinte, a que recebeu")]
    public async Task Alterar_BancaDoEdital_CriaOCadastroEAvancaARevisao()
    {
        RevisaoDoRegistro primeira = (await _cenario.Alterar(_cenario.SegundaDocumental, Validos, Lida("\"0\""))).Value!;
        RevisaoDoRegistro segunda = (await _cenario.Alterar(_cenario.SegundaDocumental, new("Banca B", null, null), Lida(primeira.ETag))).Value!;

        segunda.Should().NotBe(primeira);
        CadastroDaBanca cadastro = _cenario.Processo.Cadastros.Gravados.Should().ContainSingle().Which;
        (cadastro.Id, cadastro.Nome, cadastro.Local, cadastro.CadastradaEm).Should().Be((_cenario.SegundaDocumental, "Banca B", null, null));
        cadastro.PeriodosDeTrabalho.Should().BeEmpty("o que não vem no pedido é apagado");
    }

    [Fact(DisplayName = "As bancas paralelas são bloqueadas antes de ler o cadastro, e a revisão se confere depois")]
    public async Task Alterar_BloqueiaAntesDeLer()
    {
        (await _cenario.Alterar(_cenario.SegundaDocumental, Validos, Lida("\"0\""))).IsSuccess.Should().BeTrue();

        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "lê a última versão", "trava as bancas paralelas", "lê o cadastro",
            "lê quem atua na banca", "inclui o cadastro", "salva");
    }

    [Fact(DisplayName = "A mudança recusada na banca do edital não cria o cadastro dela")]
    public async Task Alterar_BancaDoEditalRecusada_NaoCriaCadastro()
    {
        (await _cenario.Alterar(_cenario.SegundaDocumental, Invalidos, Lida("\"0\""))).IsFailure.Should().BeTrue();

        _cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
        _cenario.Processo.Roteiro.Should().NotContain("salva");
    }

    [Fact(DisplayName = "A banca da etapa só é achada com a etapa dela")]
    public async Task Alterar_BancaDaEtapa_ExigeAEtapa()
    {
        Result<RevisaoDoRegistro> semEtapa = await _cenario.Alterar(_cenario.Hetero, Validos, Lida("\"0\""));
        Result<RevisaoDoRegistro> comEtapa = await _cenario.Alterar(_cenario.Hetero, Validos, Lida("\"0\""), _cenario.Etapa);

        semEtapa.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        comEtapa.IsSuccess.Should().BeTrue();
    }

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        Guid encerrada = await _cenario.CadastradaAsync();
        Guid aberta = await _cenario.CadastradaAsync();
        (await _cenario.Encerrar(encerrada)).IsSuccess.Should().BeTrue();
        return
        [
            await _cenario.SemPermissaoAsync(() => RecusasAsync(_cenario.Alterar(Guid.CreateVersion7(), Invalidos, PrecondicaoIfMatch.Ausente))),
            await RecusasAsync(_cenario.Alterar(Guid.CreateVersion7(), Invalidos, PrecondicaoIfMatch.Ausente)),
            await RecusasAsync(_cenario.Alterar(encerrada, Invalidos, PrecondicaoIfMatch.Ausente)),
            await RecusasAsync(_cenario.Alterar(encerrada, Invalidos, Lida("\"0\""))),
            await RecusasAsync(_cenario.Alterar(encerrada, Invalidos, Lida("\"4\""))),
            await RecusasAsync(_cenario.Alterar(aberta, Invalidos, Lida("\"3\""))),
            await RecusasAsync(_cenario.Alterar(aberta, Validos with { Nome = "Banca B" }, Lida("\"3\""))),
        ];
    }
}
