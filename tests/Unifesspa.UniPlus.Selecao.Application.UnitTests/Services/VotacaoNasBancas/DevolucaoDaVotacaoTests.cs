namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DevolucaoDaVotacaoTests
{
    [Fact]
    public async Task Devolver_CadastroDecididoPorVotacao_VoltaAEmAnaliseSemParecerVigente()
    {
        (CenarioDeVotacaoDeTeste caso, _) = await RegistroDoParecerDaVotacaoTests.ComParecerAsync();

        CadastroDevolvidoDto devolvido = (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).Value!;

        devolvido.Situacao.Should().Be("EM_ANALISE");
        caso.Cadastro.Avaliacao.ParecerVigenteId.Should().BeNull();
        caso.Cenario.Avaliacoes.Received(1).AdicionarDevolucao(Arg.Is<DevolucaoDaAvaliacao>(devolucao => devolucao.Id == devolvido.DevolucaoId));
    }

    [Fact]
    public async Task Devolver_DepoisDaDevolucao_ABancaDecideNaNovaVotacaoERegistraOutroParecer()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await RegistroDoParecerDaVotacaoTests.ComParecerAsync();
        (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        await DecidirDeNovoAsync(caso, numero: 2);
        ParecerDaVotacaoRegistradoDto parecer = (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo, numero: 2)).Value!;

        parecer.NumeroDaVotacao.Should().Be(2);
        caso.Cadastro.Avaliacao.ParecerVigenteId.Should().Be(parecer.ParecerId);
    }

    [Fact]
    public async Task Devolver_VotacaoAbertaComVersaoVelhaESemJustificativa_DevolveTodasAsRecusas()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        Result<CadastroDevolvidoDto> resultado = await caso.Cenario.Atos.DevolverAsync(
            caso.Cadastro, justificativa: " ", PrecondicaoIfMatch.DeTags(["\"outra\""]));

        resultado.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida,
            AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou, AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida);
        caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarDevolucao(default!);
    }

    [Fact]
    public async Task Devolver_VotacaoEncerradaSemParecer_GravaADevolucaoDaVotacao()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        CadastroDevolvidoDto devolvido = (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).Value!;

        devolvido.Situacao.Should().Be("EM_ANALISE");
        caso.Cenario.Avaliacoes.Received(1).AdicionarDevolucao(
            Arg.Is<DevolucaoDaAvaliacao>(devolucao => devolucao.VotacaoId != null && devolucao.ParecerId == null));
        caso.Cenario.Avaliacoes.Received(1).RenovarVersaoDaLinha(caso.Cadastro.Avaliacao);
    }

    [Fact]
    public async Task Devolver_VotacaoSemParecer_SoANovaVotacaoRecebeOParecer()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await RegistroDoParecerDaVotacaoTests.DecididoAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);
        (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();

        Result<ParecerDaVotacaoRegistradoDto> naDevolvida = await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo);
        await DecidirDeNovoAsync(caso, numero: 2);
        ParecerDaVotacaoRegistradoDto naNova = (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo, numero: 2)).Value!;

        naDevolvida.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(VotacaoDaBancaErrorCodes.EmCurso);
        naNova.NumeroDaVotacao.Should().Be(2);
    }

    [Fact]
    public async Task Abrir_VotacaoEncerradaSemParecer_QuemConduzPodeDevolver()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        CadastroAbertoDto aberto = (await caso.Cenario.AbrirAsync(caso.Cadastro.Avaliacao.Id)).Value!;

        aberto.PodeDevolver.Should().BeTrue();
        aberto.ImpedimentosDaDevolucao.Should().BeEmpty();
    }

    private static async Task DecidirDeNovoAsync(CenarioDeVotacaoDeTeste caso, int numero)
    {
        foreach (DesignacaoNaBanca quem in new[] { caso.Cenario.Atos.Integrante, caso.Cenario.Atos.Presidencia })
        {
            caso.Cenario.AtuarComo(quem);
            (await caso.Cenario.Atos.VotarAsync(caso.Cadastro, numero: numero)).IsSuccess.Should().BeTrue();
        }

        (await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro, numero)).IsSuccess.Should().BeTrue();
    }
}
