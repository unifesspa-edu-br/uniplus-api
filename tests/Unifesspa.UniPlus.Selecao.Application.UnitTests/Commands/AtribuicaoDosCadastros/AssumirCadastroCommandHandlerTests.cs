namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AssumirCadastroCommandHandlerTests
{
    [Fact]
    public async Task Handle_CadastroLivre_PassaAQuemAssumeEGravaAAtribuicao()
    {
        CenarioDaAssuncaoDeTeste cenario = new();

        CadastroAssumidoDto assumido = (await cenario.AssumirAsync()).Value!;

        assumido.AvaliacaoId.Should().Be(cenario.Avaliacao.Id);
        assumido.AtribuidaEm.Should().Be(CenarioDaAssuncaoDeTeste.Instante);
        cenario.Avaliacao.DesignacaoId.Should().Be(cenario.Designacao.Id);
        cenario.Avaliacoes.Received(1).Adicionar(Arg.Is<AtribuicaoDaAvaliacao>(atribuicao => atribuicao.Id == assumido.AtribuicaoId));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CadastroLivre_TomaAsTravasEmOrdemESoDepoisLeORelogioEODado()
    {
        CenarioDaAssuncaoDeTeste cenario = new();

        await cenario.AssumirAsync();

        Received.InOrder(() => TravasSeguidasDasLeituras(cenario));
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task Handle_AcessoPerdidoDuranteAEspera_RecusaSozinhaSemLerOCadastro(ResultadoDoAcesso acesso)
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.DecidirAcesso(acesso);
        cenario.EntrarEmVigorOutraVersao();

        await ConferirDesignacaoMudouAsync(cenario);
    }

    [Fact]
    public async Task Handle_PessoaForaDeExercicio_RecusaSozinhaSemLerOCadastro()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.Designacoes.ObterEmExercicioAsync(default, default!, default, default).ReturnsForAnyArgs((DesignacaoNaBanca?)null);

        await ConferirDesignacaoMudouAsync(cenario);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_VersaoVigenteOutraOuAusente_RecusaPorConfiguracaoAlterada(bool outraVersao)
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        if (outraVersao)
            cenario.EntrarEmVigorOutraVersao();
        else
            cenario.DefinirVigente(null);

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact]
    public async Task Handle_CadastroDeOutraBancaEVersaoAlterada_RecusaPelosDoisSemConferirOCadastro()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.RetirarOCadastroDaBanca();
        cenario.EntrarEmVigorOutraVersao();

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou, AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);

        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ContarDaDesignacaoAsync(default, default);
    }

    [Fact]
    public async Task Handle_CadastroInexistente_RecusaComoNaoEncontrado()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.RetirarOCadastroDaBanca();

        await ConferirRecusasAsync(cenario, AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Handle_BancaQueNaVersaoDaChamadaDecidePorVotacao_RecusaComoNaoEncontrado() =>
        await ConferirRecusasAsync(new(BancaDeVotacao()), AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);

    [Theory]
    [InlineData("MANUAL")]
    [InlineData("AUTOMATICA")]
    [InlineData(null)]
    public async Task Handle_BancaSemEscolhaPeloAvaliador_Recusa(string? forma) =>
        await ConferirRecusasAsync(new(BancaQueAvaliaCadastrosDeTeste.Criar(forma: forma)), BancaErrorCodes.NaoPermiteAssumir);

    [Fact]
    public async Task Handle_CadastroComOutraPessoa_Recusa()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.EntregarAOutraPessoa();

        await ConferirRecusasAsync(cenario, AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
    }

    [Fact]
    public async Task Handle_PessoaNoLimiteDaVersaoDaChamada_Recusa()
    {
        CenarioDaAssuncaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 2));
        cenario.ComCadastrosEmAnalise(2);

        await ConferirRecusasAsync(cenario, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(null, 500)]
    public async Task Handle_AbaixoDoLimiteOuSemLimiteDeclarado_Assume(int? limite, int emAnalise)
    {
        CenarioDaAssuncaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite));
        cenario.ComCadastrosEmAnalise(emAnalise);

        (await cenario.AssumirAsync()).IsSuccess.Should().BeTrue();
    }

    // O último dia do envio é 15/01/2026 em Belém; o instante do pedido é o mesmo dia, depois do horário do fim.
    [Theory]
    [InlineData(-1, true)]
    [InlineData(-13, false)]
    public async Task Handle_AteOFimDoUltimoDiaDoEnvio_Recusa(int horas, bool recusa)
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.EncerrarOEnvioEm(CenarioDaAssuncaoDeTeste.Instante.AddHours(horas));

        if (recusa)
            await ConferirRecusasAsync(cenario, AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        else
            (await cenario.AssumirAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_CadastroDeOutraBancaDuranteOEnvio_RecusaSoComoNaoEncontrado()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.EncerrarOEnvioEm(CenarioDaAssuncaoDeTeste.Instante.AddDays(3));
        cenario.RetirarOCadastroDaBanca();

        await ConferirRecusasAsync(cenario, AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Handle_TodasAsRecusasQueOcorremJuntas_DevolveASequenciaCompletaDoContrato()
    {
        CenarioDaAssuncaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 1, forma: "MANUAL"));
        cenario.EntrarEmVigorOutraVersao();
        cenario.EncerrarOEnvioEm(CenarioDaAssuncaoDeTeste.Instante.AddDays(3));
        cenario.EntregarAOutraPessoa();
        cenario.ComCadastrosEmAnalise(1);

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou, AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento,
            BancaErrorCodes.NaoPermiteAssumir, AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
    }

    [Fact]
    public async Task Handle_VersaoDaChamadaIlegivel_InterrompeComoErro()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.TornarIlegivelAVersaoDaChamada();

        await FluentActions.Awaiting(cenario.AssumirAsync).Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_OutraPessoaGravouAntes_DescartaERecusaComoJaAtribuido(bool pelaVersaoDaLinha)
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(pelaVersaoDaLinha ? new DbUpdateConcurrencyException() : Unicidade("ux_atribuicoes_da_avaliacao_primeira"));

        Result<CadastroAssumidoDto> resultado = await cenario.AssumirAsync();

        resultado.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_OutraRestricaoViolada_PropagaAExcecao()
    {
        CenarioDaAssuncaoDeTeste cenario = new();
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unicidade("ux_outra"));

        await FluentActions.Awaiting(cenario.AssumirAsync).Should().ThrowAsync<DbUpdateException>();
    }

    private static void TravasSeguidasDasLeituras(CenarioDaAssuncaoDeTeste cenario)
    {
        Guid banca = cenario.Ato.Vinculos.BancaId;
        _ = cenario.Processos.TravarParaLeituraAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
        _ = cenario.Composicoes.TravarParaDecidirAsync(cenario.ProcessoId, banca, Arg.Any<CancellationToken>());
        _ = cenario.Designacoes.TravarDaPessoaAsync(banca, CenarioDaAssuncaoDeTeste.Pessoa, Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.TravarAsync(cenario.Avaliacao.Id, banca, Arg.Any<CancellationToken>());
        _ = cenario.Relogio.GetUtcNow();
        _ = cenario.Verificador.AvaliarAsync(PermissaoSelecao.AvaliacoesAvaliar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.ObterNaBancaAsync(cenario.Avaliacao.Id, banca, Arg.Any<CancellationToken>());
    }

    private static BancaDaEtapa BancaDeVotacao() => BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista);

    private static DbUpdateException Unicidade(string restricao) =>
        new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: restricao));

    private static async Task ConferirDesignacaoMudouAsync(CenarioDaAssuncaoDeTeste cenario)
    {
        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.DesignacaoMudou);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterNaBancaAsync(default, default, default);
    }

    private static async Task ConferirRecusasAsync(CenarioDaAssuncaoDeTeste cenario, params string[] codigos)
    {
        Guid? atribuicaoAnterior = cenario.Avaliacao.AtribuicaoVigenteId;

        Result<CadastroAssumidoDto> resultado = await cenario.AssumirAsync();

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(codigos.Select(static codigo => ((string?)null, codigo)));
        cenario.Avaliacao.AtribuicaoVigenteId.Should().Be(atribuicaoAnterior);
        cenario.Avaliacoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
