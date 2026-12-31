namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

/// <summary>O que a lista das análises com bancas mostra do cadastro que a unidade mantém.</summary>
public sealed class BancasNaListaDasAnalisesTests
{
    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As bancas do edital e as cadastradas vêm na mesma lista, com a origem, e o que a unidade não informou vem nulo ou vazio")]
    public async Task Listar_TrazAsDoEditalEAsCadastradas()
    {
        Guid cadastrada = await _cenario.CadastradaAsync();

        AnaliseComBancasDto analise = await DocumentalAsync();

        analise.Bancas.Select(static banca => (banca.BancaId, banca.Numero, banca.Nome, banca.Local, banca.Situacao.Codigo, banca.BancaDeOrigemId, banca.Etag))
            .Should().Equal(
                (_cenario.Documental, 1, null, null, "EM_FUNCIONAMENTO", null, "\"0\""),
                (_cenario.SegundaDocumental, 2, null, null, "EM_FUNCIONAMENTO", null, "\"0\""),
                (cadastrada, 3, "Banca A", "Bloco 1", "EM_FUNCIONAMENTO", _cenario.Documental, "\"3\""));
        analise.Bancas[0].PeriodosDeTrabalho.Should().BeEmpty();
        analise.Bancas[2].PeriodosDeTrabalho.Should().Equal(
            new PeriodoDeTrabalhoDaBancaDto(1, Periodo(1).IniciaEm!.Value, Periodo(1).TerminaEm!.Value));
    }

    [Fact(DisplayName = "A banca encerrada continua na lista, com a situação, seja do edital ou cadastrada")]
    public async Task Listar_Encerradas_ContinuamNaLista()
    {
        Guid cadastrada = await _cenario.CadastradaAsync();
        (await _cenario.Encerrar(cadastrada)).IsSuccess.Should().BeTrue();
        (await _cenario.Encerrar(_cenario.Documental)).IsSuccess.Should().BeTrue();

        (await DocumentalAsync()).Bancas.Select(static banca => banca.Situacao.Codigo).Should().Equal("ENCERRADA", "EM_FUNCIONAMENTO", "ENCERRADA");
    }

    [Fact(DisplayName = "A revisão que a lista mostra é a que a mudança seguinte aceita, na banca e nos parâmetros da entrevista")]
    public async Task Listar_RevisoesServemAMudancaSeguinte()
    {
        Guid cadastrada = await _cenario.CadastradaAsync();
        (await _cenario.DefinirParametros(_cenario.Hetero, 20, Lida((await HeteroAsync()).EtagDosParametrosDaEntrevista), _cenario.Etapa)).IsSuccess.Should().BeTrue();

        AnaliseComBancasDto hetero = await HeteroAsync();
        string daBanca = (await DocumentalAsync()).Bancas.Single(banca => banca.BancaId == cadastrada).Etag;

        (hetero.DuracaoDaEntrevistaEmMinutos, hetero.EtagDosParametrosDaEntrevista).Should().Be((20, "\"1\""));
        (await _cenario.DefinirParametros(_cenario.Hetero, 30, Lida(hetero.EtagDosParametrosDaEntrevista), _cenario.Etapa)).IsSuccess.Should().BeTrue();
        (await _cenario.Alterar(cadastrada, new("Banca B", null, null), Lida(daBanca))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A lista das análises do processo inteiro traz também a banca cadastrada, numerada depois das do edital")]
    public async Task ListarDoProcesso_TrazACadastrada()
    {
        Guid cadastrada = await _cenario.CadastradaAsync();

        AnaliseComBancasDoProcessoDto analise = (await _cenario.Processo.ListarDoProcesso()).Value!.Analises
            .Single(analise => analise.BancaDeclaradaId == _cenario.Documental);

        analise.Bancas.Should().Equal(
            new BancaDaAnaliseNoProcessoDto(_cenario.Documental, 1),
            new BancaDaAnaliseNoProcessoDto(_cenario.SegundaDocumental, 2),
            new BancaDaAnaliseNoProcessoDto(cadastrada, 3));
    }

    [Fact(DisplayName = "A lista traz as tolerâncias de atraso e a antecedência mínima do aviso que a unidade definiu")]
    public async Task Listar_ComParametros_TrazCadaUm()
    {
        (await _cenario.DefinirParametros(_cenario.Hetero, 20, Lida("\"0\""), _cenario.Etapa, daPessoaCandidata: 0, daBanca: 15, antecedencia: 48)).IsSuccess.Should().BeTrue();

        AnaliseComBancasDto analise = await HeteroAsync();

        (analise.DuracaoDaEntrevistaEmMinutos, analise.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, analise.ToleranciaDeAtrasoDaBancaEmMinutos,
            analise.AntecedenciaMinimaDeAvisoEmHoras).Should().Be((20, 0, 15, 48));
    }

    [Fact(DisplayName = "Sem parâmetros informados, a análise vem sem eles e com a revisão zero")]
    public async Task Listar_SemParametros_RevisaoZero()
    {
        AnaliseComBancasDto analise = await HeteroAsync();

        (analise.DuracaoDaEntrevistaEmMinutos, analise.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, analise.ToleranciaDeAtrasoDaBancaEmMinutos,
            analise.AntecedenciaMinimaDeAvisoEmHoras, analise.EtagDosParametrosDaEntrevista).Should().Be((null, null, null, null, "\"0\""));
        analise.DiscussaoGravada.Should().BeNull();
    }

    [Fact(DisplayName = "A lista traz a escolha sobre a gravação da discussão")]
    public async Task Listar_ComEscolha_TrazGravacao()
    {
        DefinirParametrosDaEntrevistaCommand comando = new(
            new(_cenario.Processo.ProcessoId, _cenario.Processo.FaseId, _cenario.Etapa, _cenario.Hetero), 20, null, null, null, false, Lida("\"0\""));
        (await _cenario.DefinirParametros(comando)).IsSuccess.Should().BeTrue();

        (await HeteroAsync()).DiscussaoGravada.Should().BeFalse();
    }

    [Fact(DisplayName = "A lista traz o período do cronograma de cada análise, nulo onde nada o limita")]
    public async Task Listar_TrazOPeriodoDoCronograma()
    {
        DateTimeOffset inicio = CenarioDaFormaDeEncaminhamento.Agora.AddDays(20);
        CenarioDoCadastroDasBancas comPeriodo = new(periodoDaFase: (inicio, inicio.AddDays(20)));

        (await comPeriodo.Processo.Listar()).Value!.Analises.Should().NotBeEmpty().And
            .OnlyContain(analise => analise.InicioDoPeriodo == inicio && analise.FimDoPeriodo == inicio.AddDays(20));
        (await _cenario.Processo.Listar()).Value!.Analises.Should()
            .OnlyContain(static analise => analise.InicioDoPeriodo == null && analise.FimDoPeriodo == null);
    }

    private Task<AnaliseComBancasDto> DocumentalAsync() => AnaliseAsync(_cenario.Documental);

    private Task<AnaliseComBancasDto> HeteroAsync() => AnaliseAsync(_cenario.Hetero);

    private async Task<AnaliseComBancasDto> AnaliseAsync(Guid declarada) =>
        (await _cenario.Processo.Listar()).Value!.Analises.Single(analise => analise.BancaDeclaradaId == declarada);
}
