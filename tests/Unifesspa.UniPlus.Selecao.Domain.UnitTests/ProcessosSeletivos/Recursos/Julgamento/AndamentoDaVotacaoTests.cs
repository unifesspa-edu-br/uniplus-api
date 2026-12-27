namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;
using CodigosDaVotacao = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>Quantos votos a proposta atual pede e tem, o placar encerrado e o que impede encerrar (UNI-REQ-0275).</summary>
public sealed class AndamentoDaVotacaoTests
{
    private readonly JulgamentoDeTeste _teste = new();

    [Fact]
    public void Andamento_SemProposta_EhNulo() => _teste.Andamento().Should().BeNull();

    [Fact]
    public void Andamento_VotoMudadoContaUmaVez()
    {
        _teste.Propor();
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);

        _teste.Andamento().Should().Be(new AndamentoDaVotacao(2, 1, EncerraSozinha: false, Encerrada: null));
        _teste.Andamento()!.Faltam.Should().Be(1);
    }

    [Fact]
    public void Andamento_NovaPropostaRecomecaSemVotos()
    {
        _teste.Propor();
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Propor();

        _teste.Andamento()!.VotosRegistrados.Should().Be(0);
    }

    [Fact]
    public void Andamento_VotosAlemDoQuorum_NaoFaltaNenhum()
    {
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Vice, Favoravel);
        _teste.Votar(_teste.Integrante, Favoravel);

        (_teste.Andamento()!.VotosRegistrados, _teste.Andamento()!.Faltam).Should().Be((3, 0));
    }

    [Fact]
    public void Andamento_VotoDeTodosOsTitulares_EncerraSozinha()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.TodosVotam);
        teste.Propor();

        teste.Andamento()!.EncerraSozinha.Should().BeTrue();
    }

    [Fact]
    public void Andamento_Encerrada_TrazOPlacar()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);

        VotacaoDoJulgamento encerrada = _teste.Andamento()!.Encerrada!;
        (encerrada.SentidoApurado, encerrada.Favoraveis, encerrada.Desfavoraveis).Should().Be((Favoravel, 2, 0));
    }

    [Fact]
    public void Impedimentos_TodosOsQueAConsultaInforma_SaemJuntos()
    {
        _teste.Propor();
        _teste.Banca.Revogar(_teste.Presidencia, 0);

        _teste.Impedimentos(_teste.Vice, dia: 0).Should().Equal(
            Codigos.PrazoEmCurso, CodigosDaVotacao.DesignacaoIncompleta, CodigosDaVotacao.FaltamVotos);
    }

    [Fact]
    public void Impedimentos_SemProposta() => _teste.Impedimentos(_teste.Presidencia).Should().Equal(Codigos.VotoSemProposta);

    [Fact]
    public void Impedimentos_FaltaDeMaioria_SoApareceNoPedidoDeEncerramento()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.EmpateExigeNovaVotacao);
        teste.Propor();
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Desfavoravel);

        teste.Impedimentos(teste.Presidencia).Should().BeEmpty();
        teste.Encerrar(teste.Presidencia).Errors.Select(static erro => erro.Error.Code).Should().Equal(Codigos.VotacaoSemMaioria);
    }

    [Fact]
    public void Impedimentos_QuorumEVotosBastantes_Nenhum()
    {
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);

        _teste.Impedimentos(_teste.Presidencia).Should().BeEmpty();
    }
}
