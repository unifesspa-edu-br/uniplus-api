namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Na banca que decide por votação, quem a compõe lê todos os cadastros que ela recebeu, sem assumir nenhum.</summary>
public sealed class LeituraPelaBancaQueVotaTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Listar_CadastroRecebido_FicaEmAnaliseSemEstarComNinguem()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        cenario.Listar(cenario.Receber(cenario.Publicar()));

        CadastroDaBancaDto item = (await cenario.ListarAsync()).Value!.Itens.Single();

        (item.Situacao, item.AtribuidaAMim, item.AtribuidaA).Should().Be(("EM_ANALISE", false, null));
    }

    [Fact]
    public async Task Listar_QuemSoAvalia_InformaAConsultaAsVersoesComVotacao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        Guid versao = cenario.Publicar();
        cenario.Receber(versao);

        await cenario.ListarAsync();

        await cenario.Reader.Received(1).ListarAsync(Arg.Is<PedidoDeCadastros>(pedido => pedido.Visiveis.BancaId == cenario.Banca.Id && pedido.Visiveis.VersoesComVotacao.Single() == versao), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_ModoAlteradoEntreAsVersoes_CadaCadastroSegueOModoDaSuaChamada()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido daVotacao = cenario.Receber(cenario.Publicar());
        CadastroRecebido doAtoIndividual = cenario.Receber(PublicarComAtoIndividual(cenario));
        cenario.Listar(daVotacao, doAtoIndividual);

        ListaDeCadastrosDaBanca lista = (await cenario.ListarAsync()).Value!;

        lista.Itens.Select(static item => item.Situacao).Should().Equal("EM_ANALISE", "DISPONIVEL");
        (await cenario.AbrirAsync(daVotacao.Avaliacao.Id)).IsSuccess.Should().BeTrue();
        (await cenario.AbrirAsync(doAtoIndividual.Avaliacao.Id)).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }

    [Fact]
    public async Task Resumir_ChamadaComVotacao_InformaOInicioDaAnaliseSemPermitirAssumirNemLimite()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        cenario.Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs(
            [new OrigemDosCadastros(cadastro.Encaminhamento.ChamadaId, cadastro.Encaminhamento.NumeroDaChamada,
                cadastro.Encaminhamento.VersaoConfiguracaoId, "LB_PPI")]);

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;

        resumo.Chamadas.Should().Equal(new ChamadaNoResumoDto(
            cadastro.Encaminhamento.ChamadaId, CenarioDaConsultaDosCadastros.NumeroDaChamadaRecebida, false, null, new DateOnly(2027, 2, 2)));
        resumo.MinhasEmAnalise.Should().Be(0);
    }

    [Fact]
    public async Task Abrir_CadastroQueNaoEstaComNinguem_QuemSoAvaliaAbre()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        (aberto.AvaliacaoId, aberto.Situacao, aberto.AtribuidaAMim, aberto.AtribuidaA)
            .Should().Be((cadastro.Avaliacao.Id, "EM_ANALISE", false, null));
    }

    [Fact]
    public async Task Ler_QuemSoConduz_VeEAbreTodosOsCadastros()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.AvaliacoesConduzir, PermissaoSelecao.AvaliacoesConsultar);
        (Guid cadastro, Guid arquivo) = ReceberComArquivo(cenario);

        (await cenario.ListarAsync()).IsSuccess.Should().BeTrue();
        (await cenario.AbrirAsync(cadastro)).Value!.Situacao.Should().Be("EM_ANALISE");
        (await cenario.AbrirArquivoAsync(cadastro, arquivo)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Ler_QuemSoConduz_ListaTodosVeOResumoEAbreCadaCadastro()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.AvaliacoesConduzir, PermissaoSelecao.AvaliacoesConsultar);
        CadastroRecebido[] recebidos = ReceberDois(cenario);

        ResumoDosCadastrosDto resumo = (await cenario.ResumirAsync()).Value!;
        ListaDeCadastrosDaBanca lista = (await cenario.ListarAsync()).Value!;

        (resumo.PodeConduzir, resumo.Chamadas.Count).Should().Be((true, 2));
        lista.Itens.Select(static item => item.AvaliacaoId).Should().Equal(recebidos.Select(static c => c.Avaliacao.Id));
        await cenario.Reader.Received(1).ListarAsync(Arg.Is<PedidoDeCadastros>(pedido => pedido.Filtro.DesignacaoId == null), Arg.Any<CancellationToken>());
        foreach (CadastroRecebido recebido in recebidos) { (await cenario.AbrirAsync(recebido.Avaliacao.Id)).IsSuccess.Should().BeTrue(); }
    }

    [Fact]
    public async Task AbrirArquivo_CadastroQueNaoEstaComNinguem_QuemSoAvaliaAbre()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        (Guid cadastro, Guid arquivo) = ReceberComArquivo(cenario);

        Result<AcessoArquivoDoCandidatoDto> acesso = await cenario.AbrirArquivoAsync(cadastro, arquivo);

        acesso.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Abrir_CadastroQueABancaNaoRecebeu_RespondeNaoEncontrado()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        cenario.Receber(cenario.Publicar());

        (await cenario.AbrirAsync(Guid.CreateVersion7())).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());

        await cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact]
    public async Task Ler_SemDesignacaoEmExercicio_RespondeComoProcessoInexistenteSemLerOsCadastros()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        (Guid cadastro, Guid arquivo) = ReceberComArquivo(cenario);
        cenario.Designacao = null;
        cenario.Reader.ClearReceivedCalls();

        (await cenario.ListarAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        (await cenario.ResumirAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        (await cenario.AbrirAsync(cadastro)).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        (await cenario.AbrirArquivoAsync(cadastro, arquivo)).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        cenario.Reader.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Abrir_SemPermissaoDeConsultarAAvaliacao_RespondeComoCadastroInexistenteSemLerOConteudo()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.AvaliacoesAvaliar);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());

        await cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact]
    public async Task Abrir_VotacaoConcluida_QuemConduzPodeDevolver()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);
        ParecerVigenteNoCadastroAbertoTests.Registrar(cenario, cadastro.Avaliacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        (aberto.Situacao, aberto.PodeDevolver).Should().Be(("CONCLUIDA", true));
        aberto.ImpedimentosDaDevolucao.Should().BeEmpty();
    }

    [Fact]
    public async Task Abrir_VotacaoSemParecer_QuemConduzRecebeOImpedimentoDaDevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.PodeDevolver.Should().BeFalse();
        aberto.ImpedimentosDaDevolucao.Should().ContainSingle().Which.Codigo.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_PeriodoDeEnvioEmAndamento_NemQuemVotaNemQuemConduzAbre(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(conduz ? [.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir] : DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        cenario.ReabrirOEnvio(cadastro);

        DomainError esperada = AvaliacaoDaConvocacaoErrors.EnvioEmAndamento(new DateOnly(2027, 2, 6));
        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Error.Should().Be(esperada);
        (await cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, Guid.CreateVersion7())).Error.Should().Be(esperada);
        (await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id)).Error.Should().Be(esperada);
    }

    [Fact]
    public async Task Buscar_BancaQueVota_MostraAMesmaSituacaoDaLista()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);
        cenario.AcharPeloNumero(cenario.Receber(cenario.Publicar()));

        ResultadoDaBuscaNosCadastrosDto achados = (await cenario.BuscarAsync(new(" 7000 "))).Value!;

        achados.Itens.Single().Situacao.Should().Be("EM_ANALISE");
    }

    [Fact]
    public async Task Abrir_BancaQueVota_NaoInformaOImpedimentoDoParecer()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = ParecerVigenteNoCadastroAbertoTests.Receber(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        (aberto.PodeRegistrarParecer, aberto.ImpedimentosDoParecer).Should().Be((null, null));
    }

    private static CenarioDaConsultaDosCadastros Cenario(params PermissaoSelecao[] permissoes) => new(
        BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental, modo: ModoDeDeliberacao.ColegiadaComVotacao), permissoes);

    /// <summary>Publica outra versão em que a mesma banca passa a decidir por ato individual.</summary>
    private static Guid PublicarComAtoIndividual(CenarioDaConsultaDosCadastros cenario)
    {
        BancaDaEtapa individual = BancaQueAvaliaCadastrosDeTeste.Criar(tipo: TipoDeBanca.AnaliseDocumental);
        return cenario.Processo.Publicar([BancasDaChamadaDeTeste.Etapa(1, null, BancaDaEtapa.ReconstruirDosDadosSalvos(
            cenario.Banca.Chave, cenario.Banca.Id, individual.Tipo, individual.RegraDeDeliberacao))]);
    }

    /// <summary>Dois cadastros de chamadas diferentes, que a lista e o resumo trazem.</summary>
    private static CadastroRecebido[] ReceberDois(CenarioDaConsultaDosCadastros cenario)
    {
        Guid versao = cenario.Publicar();
        CadastroRecebido[] recebidos = [cenario.Receber(versao), cenario.Receber(versao)];
        cenario.Listar(recebidos);
        cenario.Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs([.. recebidos.Select(static recebido => new OrigemDosCadastros(
            recebido.Encaminhamento.ChamadaId, recebido.Encaminhamento.NumeroDaChamada, recebido.Encaminhamento.VersaoConfiguracaoId, "LB_PPI"))]);
        return recebidos;
    }

    private static (Guid Cadastro, Guid Arquivo) ReceberComArquivo(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Armazenamento.GerarUrlLeituraAsync(default!, default!, default, default)
            .ReturnsForAnyArgs("https://armazenamento.exemplo/leitura?assinatura=ficticia");
        RegraDeComprovacao regra = ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        cenario.Exigencias.Add(regra);
        Guid cadastro = cenario.Receber(cenario.Publicar()).Avaliacao.Id;
        return (cadastro, cenario.Documentos.Entregar(cenario.EnvioDaInscricao, regra.DocumentoExigido!, membro: null).Single().Id);
    }
}
