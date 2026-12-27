namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>Quando a proposta pode ser devolvida, o que muda no julgamento e as recusas, juntas e na ordem.</summary>
public sealed class DevolucaoDaPropostaTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact]
    public void Devolver_ComVotacaoEmCurso_RegistraQuemQuandoEAJustificativaCifrada()
    {
        PropostaDoJulgamento proposta = _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);

        DevolucaoDaProposta devolucao = _teste.Devolver(dia: 3).Value!;

        proposta.Devolucao.Should().BeSameAs(devolucao);
        devolucao.PropostaId.Should().Be(proposta.Id);
        devolucao.Justificativa.Should().BeSameAs(JulgamentoDeTeste.JustificativaCifrada);
        (devolucao.DevolvidaPorEmissor, devolucao.DevolvidaPorContaId).Should().Be(("emissor", "presidencia"));
        devolucao.DevolvidaEm.Should().Be(BancaDeTeste.Dia(3));
    }

    [Fact]
    public void Devolver_FavoravelSemMelhora_AceitaDepoisDoEncerramentoEPermitePropostaNova()
    {
        JulgamentoDeTeste teste = new(tipo: TipoMotivoDeDecisao.Classificacao);
        PropostaDoJulgamento devolvida = teste.Propor();
        teste.EncerrarVotacao(Favoravel);

        teste.Devolver().IsSuccess.Should().BeTrue();
        teste.Julgamento.PropostaAtual.Should().BeNull();
        PropostaDoJulgamento nova = teste.Propor();

        teste.Julgamento.PropostaAtual.Should().BeSameAs(nova);
        nova.Numero.Should().Be(2);
        nova.Votos.Should().BeEmpty();
        devolvida.Votos.Should().HaveCount(2);
        devolvida.Votacao.Should().NotBeNull();
    }

    [Theory]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, true)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, false)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, false)]
    public void Devolver_VotacaoEncerradaNosDemaisCasos_Recusa(TipoMotivoDeDecisao materia, bool favoravel)
    {
        JulgamentoDeTeste teste = new(tipo: materia);
        PropostaDoJulgamento proposta = teste.Propor();
        teste.EncerrarVotacao(favoravel ? Favoravel : Desfavoravel);

        CodigosDe(teste.Devolver()).Should().Equal(Codigos.VotacaoEncerrada);
        proposta.Devolucao.Should().BeNull();
    }

    [Fact]
    public void PropostaDevolvida_NaoAceitaVotoEncerramentoDevolucaoNemDecisao()
    {
        Guid devolvida = _teste.Propor().Id;
        _teste.Devolver().IsSuccess.Should().BeTrue();
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);

        CodigosDe(_teste.Votar(_teste.Integrante, Favoravel, propostaId: devolvida)).Should().Equal(Codigos.VotoSemProposta);
        CodigosDe(_teste.Encerrar(_teste.Presidencia, propostaId: devolvida)).Should().Equal(Codigos.VotoSemProposta);
        CodigosDe(_teste.Devolver(propostaId: devolvida)).Should().Equal(Codigos.VotoSemProposta);
        CodigosDe(_teste.Decidir(_teste.Pedido(motivo) with { PropostaId = devolvida }, [motivo])).Should().Equal(Codigos.VotoSemProposta);
    }

    [Fact]
    public void Devolver_EmpateDesfeitoPeloVotoDesfavoravelDaPresidencia_Recusa()
    {
        JulgamentoDeTeste teste = new(tipo: TipoMotivoDeDecisao.Classificacao);
        PropostaDoJulgamento proposta = teste.Propor();
        teste.Votar(teste.Presidencia, Desfavoravel);
        teste.Votar(teste.Integrante, Favoravel);
        teste.Encerrar(teste.Presidencia).IsSuccess.Should().BeTrue();

        proposta.FavoravelSemMelhora.Should().BeFalse();
        CodigosDe(teste.Devolver()).Should().Equal(Codigos.VotacaoEncerrada);
    }

    [Fact]
    public void Devolver_JulgamentoConcluido_TodasAsRecusasSaemNaOrdem()
    {
        _teste.Concluir();

        CodigosDe(_teste.Devolver(null, DentroDoPrazo)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada, Codigos.JustificativaInvalida);
    }

    [Fact]
    public void Devolver_SemPropostaOuComOutra_RecusaSemConferirAVotacao()
    {
        CodigosDe(_teste.Devolver(null, DentroDoPrazo)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.VotoSemProposta, Codigos.JustificativaInvalida);
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);
        CodigosDe(_teste.Devolver(null, propostaId: Guid.CreateVersion7())).Should().Equal(Codigos.PropostaMudou, Codigos.JustificativaInvalida);
    }

    [Fact]
    public void UltimaDevolucao_EhADaPropostaDevolvidaMaisRecenteMesmoHavendoOutraDepois()
    {
        _teste.Propor();
        _teste.Julgamento.UltimaDevolucao.Should().BeNull();
        _teste.Devolver(dia: 2);
        _teste.Propor();
        DevolucaoDaProposta segunda = _teste.Devolver(dia: 3).Value!;

        _teste.Propor();

        _teste.Julgamento.UltimaDevolucao.Should().BeSameAs(segunda);
    }

    [Fact]
    public void UltimaDevolucao_RecursoEncaminhadoDeNovo_NaoLevaADaBancaAnterior()
    {
        _teste.Propor();
        _teste.Devolver(dia: 2);
        EncaminhamentoDoRecurso anterior = _teste.Julgamento.EncaminhamentoAtual!;

        _teste.Julgamento.Encaminhar(Guid.CreateVersion7(), anterior.VersaoRegenteId, BancaDeTeste.Dia(3)).IsSuccess.Should().BeTrue();

        _teste.Julgamento.UltimaDevolucao.Should().BeNull();
    }

    [Fact]
    public void Devolver_PropostaJaDevolvida_NaoSubstituiORegistro()
    {
        PropostaDoJulgamento proposta = _teste.Propor();
        DevolucaoDaProposta devolucao = _teste.Devolver().Value!;

        FluentActions.Invoking(() => proposta.Devolver(JulgamentoDeTeste.JustificativaCifrada, _teste.Presidencia.Pessoa, BancaDeTeste.Dia(4)))
            .Should().Throw<InvalidOperationException>();

        proposta.Devolucao.Should().BeSameAs(devolucao);
    }
}
