namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReaberturaDaPreAnaliseTests : CenarioDaPreAnaliseDoCadastro
{
    [Fact]
    public async Task Reabrir_ConflitoAoSalvar_DevolveAPrecondicaoEDescartaOQueNaoSalvou()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        (await ConcluirAsync(Pedido())).IsSuccess.Should().BeTrue();
        _cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException("xmin"));

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());

        recusada.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Reabrir_ComEnvioDepoisDaConclusao_GravaAReaberturaEORascunhoDaConclusao()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync(Pedido());
        ConteudoDoRascunho? nascido = null;
        _cenario.Cifrador.CifrarAsync(Arg.Do<ConteudoDoRascunho>(conteudo => nascido = conteudo), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));

        PreAnaliseReabertaDto reaberta = (await ReabrirAsync(EnvioDepoisDaConclusao())).Value!;

        (reaberta.Situacao, reaberta.RegistradoEm).Should().Be(("EM_ANALISE", CenarioDoParecerDeTeste.Instante));
        _cenario.Avaliacao.SituacaoDaPreAnalise.Should().Be(SituacaoDaPreAnalise.Reaberta);
        _cenario.Avaliacoes.Received(1).AdicionarReabertura(Arg.Is<ReaberturaDaPreAnalise>(r => r.ConclusaoId == _gravada!.Id));
        _cenario.Rascunhos.Received(1).Adicionar(Arg.Is<RascunhoDaConferencia>(r => r.Id == nascido!.RascunhoId));
        nascido!.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Concluir_DeNovoItemAindaNaoCorrigido_RecusaOPedidoRepetido()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync(Pedido());
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(default, default, default)
            .ReturnsForAnyArgs([new ConclusaoDaConvocacao(_gravada!, _banca.Id)]);
        await ReabrirAsync(EnvioDepoisDaConclusao());

        Result<PreAnaliseConcluidaDto> repetida = await ConcluirAsync(Pedido());

        repetida.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(PedidoDeReenvioErrorCodes.JaRegistrado);
    }

    [Fact]
    public async Task Reabrir_SemEnvioNovoEComOPrazoEncerrado_RecusaPelosDois()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));
        await ConcluirAsync();

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code)
            .Should().Equal(PreAnaliseErrorCodes.SemReenvioParaRever, PreAnaliseErrorCodes.PrazoEncerrado);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_BancaEncerradaDuranteAEspera_RecusaSoPeloEncerramento()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        DuranteAEspera(_cenario.EncerrarABanca);

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_BancaEncerradaEDesignacaoMudouDuranteAEspera_RecusaPelaDesignacao()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        _cenario.Unidade.ClearReceivedCalls();
        DuranteAEspera(() =>
        {
            _cenario.EncerrarABanca();
            _cenario.Designacoes.ObterEmExercicioAsync(default, default!, default, default)
                .ReturnsForAnyArgs((DesignacaoNaBanca?)null);
        });
        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());
        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
        _cenario.Rascunhos.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await _cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reabrir_PreAnaliseNaoConcluida_RecusaSoPorIsso()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(PreAnaliseErrorCodes.NaoConcluida);
    }

    [Fact]
    public async Task Reabrir_EnvioProrrogadoDuranteAEspera_ReabrePeloPrazoNovo()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));
        await ConcluirAsync();
        DuranteAEspera(() => PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5)));

        Result<PreAnaliseReabertaDto> reaberta = await ReabrirAsync(EnvioDepoisDaConclusao());

        reaberta.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Reabrir_EnvioConfirmadoDuranteAEspera_PedeParaLerDeNovoSemDizerQueNaoHouveEnvio()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        List<ComprovanteInscricao> emitidos = [];
        DuranteAEspera(() =>
        {
            emitidos.Add(EnvioDepoisDaConclusao());
            _enviosDepoisDaLeitura.ObterEmissoesAsync(default!, default)
                .ReturnsForAnyArgs([new EmissaoDoComprovante(_cenario.Encaminhamento.InscricaoId, CenarioDoParecerDeTeste.Instante)]);
        });

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(emitidos);

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_NovaConclusaoDuranteAEspera_RecusaSemGravar()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        DuranteAEspera(() => _cenario.Avaliacoes.ObterVersaoDaLinha(_cenario.Avaliacao).Returns(CenarioDoParecerDeTeste.VersaoDaLinha + 1));

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }
}
