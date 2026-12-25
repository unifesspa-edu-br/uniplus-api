namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class CadastrarBancaCommandHandlerTests
{
    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.AnaliseNaoAceitaOutraBanca, .. RecusasDosInvalidos],
        [.. RecusasDosInvalidos],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, análise, banca a copiar e, juntas, a análise que não aceita outra, o nome, o local e os períodos")]
    public async Task Cadastrar_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
        _cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
        (await RecusasAsync(_cenario.Cadastrar(_cenario.Documental, Validos))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a permissão de designar, nada é bloqueado nem lido")]
    public async Task Cadastrar_SemPermissao_NaoBloqueiaNemLe()
    {
        await _cenario.SemPermissaoAsync(() => RecusasAsync(_cenario.Cadastrar(_cenario.Documental, Validos)));

        _cenario.Processo.Roteiro.Should().BeEmpty();
    }

    [Fact(DisplayName = "O processo é bloqueado antes de ler a versão, e a primeira banca da análise, antes de gravar a nova")]
    public async Task Cadastrar_GravaAoLadoDaPrimeira()
    {
        Guid nova = await _cenario.CadastradaAsync();

        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a primeira banca", "inclui o cadastro", "salva");
        IdentidadeDaBanca banca = _cenario.Processo.Cadastros.Bancas.Single(banca => banca.Id == nova);
        (banca.BancaDeOrigemId, banca.ProcessoSeletivoId).Should().Be((_cenario.Documental, _cenario.Processo.ProcessoId));
        CadastroDaBanca cadastro = _cenario.Processo.Cadastros.Gravados.Single();
        (cadastro.Id, cadastro.Nome, cadastro.Local, cadastro.CadastradaEm).Should().Be((nova, "Banca A", "Bloco 1", CenarioDaFormaDeEncaminhamento.Agora));
        cadastro.Alteracoes.Should().OnlyContain(static alteracao => alteracao.FeitaPorNome == "Rebeca de Teste" && alteracao.FeitaPorContaId == "conta");
    }

    [Fact(DisplayName = "A análise da etapa também recebe outra banca")]
    public async Task Cadastrar_NaEtapa_Grava()
    {
        Guid nova = (await _cenario.Cadastrar(_cenario.Hetero, Validos, etapa: _cenario.Etapa)).Value!.BancaId;

        _cenario.Processo.Cadastros.Bancas.Single(banca => banca.Id == nova).BancaDeOrigemId.Should().Be(_cenario.Hetero);
    }

    [Fact(DisplayName = "Quando a etapa declara a unidade das bancas dela, só essa unidade cadastra banca na etapa, e só a da fase, na fase")]
    public async Task Cadastrar_EtapaDeOutraUnidade_SoQuemCuida()
    {
        CenarioDoCadastroDasBancas cenario = new(unidadeDaEtapa: UnidadesDeTeste.Cga);

        cenario.Processo.SoNaUnidade(UnidadesDeTeste.Ceps, PermissaoSelecao.BancasDesignar);
        string[] naEtapaPelaFase = await RecusasAsync(cenario.Cadastrar(cenario.Hetero, Validos, etapa: cenario.Etapa));
        cenario.Processo.SoNaUnidade(UnidadesDeTeste.Cga, PermissaoSelecao.BancasDesignar);
        string[] naFasePelaEtapa = await RecusasAsync(cenario.Cadastrar(cenario.Documental, Validos));

        naEtapaPelaFase.Should().Equal(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        naFasePelaEtapa.Should().Equal(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        (await cenario.Cadastrar(cenario.Hetero, Validos, etapa: cenario.Etapa)).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Em fase sem chamadas, o período com número de chamada é recusado, e o sem número, aceito")]
    [InlineData(1, false)]
    [InlineData(null, true)]
    public async Task Cadastrar_FaseSemChamadas_SegueAFase(int? chamada, bool aceita)
    {
        CenarioDoCadastroDasBancas semChamadas = new(organizadaEmChamadas: false);

        (await semChamadas.Cadastrar(semChamadas.Documental, new("Banca A", null, [Periodo(chamada)]))).IsSuccess.Should().Be(aceita);
    }

    [Theory(DisplayName = "A composição copiada, da banca do edital ou da cadastrada, fica por confirmar na banca nova")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cadastrar_ComCopia_IncluiAsPessoasEmMontagem(bool doEdital)
    {
        Guid copiada = doEdital ? _cenario.SegundaDocumental : await _cenario.CadastradaAsync();
        _cenario.Processo.Composicoes.ObterParaLeituraAsync(_cenario.Processo.ProcessoId, _cenario.Processo.FaseId, null, copiada, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(copiada, [Presidencia(copiada)], []));

        Guid nova = (await _cenario.Cadastrar(_cenario.Documental, Validos, copiada)).Value!.BancaId;

        _cenario.Processo.Composicoes.Received(1).Adicionar(Arg.Is<DesignacaoNaBanca>(copia =>
            copia.BancaId == nova && copia.Pessoa.ContaId == "presidencia" && copia.FuncaoNaBanca == FuncaoNaBanca.Presidencia && !copia.FoiDesignada));
    }

    [Fact(DisplayName = "A banca encerrada continua a servir de origem dos integrantes")]
    public async Task Cadastrar_ComCopiaDeBancaEncerrada_Aceita()
    {
        (await _cenario.Encerrar(_cenario.SegundaDocumental)).IsSuccess.Should().BeTrue();
        _cenario.Processo.Composicoes.ObterParaLeituraAsync(
                _cenario.Processo.ProcessoId, _cenario.Processo.FaseId, null, _cenario.SegundaDocumental, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(_cenario.SegundaDocumental, [Presidencia(_cenario.SegundaDocumental)], []));

        (await _cenario.Cadastrar(_cenario.Documental, Validos, _cenario.SegundaDocumental)).IsSuccess.Should().BeTrue();

        _cenario.Processo.Composicoes.Received(1).Adicionar(Arg.Is<DesignacaoNaBanca>(static copia => copia.Pessoa.ContaId == "presidencia"));
    }

    [Fact(DisplayName = "Sem pedido de cópia, a banca nasce sem ninguém")]
    public async Task Cadastrar_SemCopia_NaoIncluiPessoas()
    {
        await _cenario.CadastradaAsync();

        _cenario.Processo.Composicoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact(DisplayName = "O período de trabalho fora do cronograma da fase é recusado ao cadastrar e ao mudar a banca")]
    public async Task CadastrarEAlterar_ForaDoCronograma_Recusa()
    {
        DateTimeOffset agora = CenarioDaFormaDeEncaminhamento.Agora;
        CenarioDoCadastroDasBancas cenario = new(periodoDaFase: (agora, agora.AddDays(10)));
        string[] recusa = [$"periodosDeTrabalho[0]: {CadastroDaBancaErrorCodes.PeriodoDeTrabalhoForaDoCronograma}"];

        (await RecusasAsync(cenario.Cadastrar(cenario.Documental, Validos))).Should().Equal(recusa);
        (await RecusasAsync(cenario.Alterar(cenario.SegundaDocumental, Validos, Lida("\"0\"")))).Should().Equal(recusa);
        cenario.Processo.Cadastros.Gravados.Should().BeEmpty();
    }

    private static DesignacaoNaBanca Presidencia(Guid banca) => DesignacaoNaBanca.Criar(banca, new("emissor", "presidencia"),
        TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, CenarioDaFormaDeEncaminhamento.Agora.AddDays(-1));

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        return
        [
            await _cenario.SemPermissaoAsync(() => RecusasAsync(_cenario.Cadastrar(_cenario.ImportacaoDoInep, Invalidos, _cenario.Hetero))),
            await RecusasAsync(_cenario.Cadastrar(_cenario.SegundaDocumental, Invalidos, _cenario.Hetero)),
            await RecusasAsync(_cenario.Cadastrar(_cenario.ImportacaoDoInep, Invalidos, _cenario.Hetero)),
            await RecusasAsync(_cenario.Cadastrar(_cenario.ImportacaoDoInep, Invalidos)),
            await RecusasAsync(_cenario.Cadastrar(_cenario.Documental, Invalidos)),
        ];
    }
}
