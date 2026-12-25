namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;
using static ParecerFinalDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.CadastroConcluidoDeTeste;

public sealed class DevolucaoDaVotacaoSemParecerTests
{
    private readonly AvaliacaoDaConvocacao _avaliacao = AvaliacaoLivre();
    private readonly AvaliacaoEmVotacaoDeTeste _teste;

    public DevolucaoDaVotacaoSemParecerTests() => _teste = new(avaliacaoId: _avaliacao.Id);

    private Result<DevolucaoDaAvaliacao> Devolver(VotacaoDaAvaliacao? decidida) =>
        _avaliacao.Devolver(Guid.CreateVersion7(), Presidencia, Justificativa, Instante, decidida);

    private ParecerDaBanca Registrar(VotacaoDaAvaliacao votacao) => _avaliacao.ConcluirPelaVotacao(votacao, _teste.Presidencia,
        Preparado(Parecer(), SentidoDoMotivo.Favoravel), Comprovantes, null, Instante);

    [Fact]
    public void Devolver_VotacaoDecididaSemParecer_RegistraAVotacaoNoLugarDoParecer()
    {
        VotacaoDaAvaliacao decidida = _teste.Decidida().Votacoes.Decisiva!;

        DevolucaoDaAvaliacao devolucao = Devolver(decidida).Value!;

        (devolucao.AvaliacaoId, devolucao.VotacaoId, devolucao.ParecerId).Should().Be((_avaliacao.Id, decidida.Id, null));
        _avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void Devolver_VotacaoComParecer_RegistraOParecerENaoAVotacao()
    {
        VotacaoDaAvaliacao decidida = _teste.Decidida().Votacoes.Decisiva!;
        ParecerDaBanca parecer = Registrar(decidida);

        DevolucaoDaAvaliacao devolucao = Devolver(decidida).Value!;

        (devolucao.ParecerId, devolucao.VotacaoId).Should().Be((parecer.Id, null));
    }

    [Fact]
    public void Devolver_VotacaoAberta_Recusa()
    {
        _teste.Votar(_teste.Presidencia);

        Result<DevolucaoDaAvaliacao> recusa = Devolver(_teste.Votacoes.Decisiva);

        recusa.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida);
    }

    // O banco não confere se a votação já foi devolvida pelo parecer: é a coleção das votações que a deixa de fora.
    [Fact]
    public void Devolver_VotacaoCujaDecisaoFoiDevolvida_Recusa()
    {
        _teste.Decidida().Devolvida();

        Result<DevolucaoDaAvaliacao> recusa = Devolver(_teste.Votacoes.Decisiva);

        recusa.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida);
    }

    // Nem se o parecer é de uma votação devolvida sem ele.
    [Fact]
    public void RegistrarParecer_NaVotacaoDevolvida_Recusa()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Devolvida().Votacoes;

        CodigosDe(votacoes.RecusasParaRegistrarParecer(Pedido(votacoes))).Should().Equal(VotacaoDaBancaErrorCodes.EmCurso);
    }

    [Fact]
    public void DaVotacaoSemParecer_CadastroComParecer_Falha()
    {
        VotacaoDaAvaliacao decidida = _teste.Decidida().Votacoes.Decisiva!;
        Registrar(decidida);

        FluentActions.Invoking(() => DevolucaoDaAvaliacao.DaVotacaoSemParecer(
                _avaliacao, decidida, Guid.CreateVersion7(), Presidencia, Justificativa, Instante))
            .Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DaVotacaoSemParecer_VotacaoQueNaoDecidiuEstaAvaliacao_Falha(bool deOutraAvaliacao)
    {
        VotacaoDaAvaliacao votacao = deOutraAvaliacao
            ? new AvaliacaoEmVotacaoDeTeste().Decidida().Votacoes.Decisiva!
            : VotacaoDaAvaliacao.Criar(_avaliacao.Id, 1, null, [], null, Instante);

        FluentActions.Invoking(() => Devolver(votacao)).Should().Throw<ArgumentException>().WithParameterName("votacao");
    }
}
