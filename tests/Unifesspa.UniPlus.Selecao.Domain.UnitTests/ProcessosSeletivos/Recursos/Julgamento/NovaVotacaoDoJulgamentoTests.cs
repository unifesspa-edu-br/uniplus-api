namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Quando o edital manda votar de novo, o empate não encerra a votação, e a banca decide mudando o voto ou com outra proposta.</summary>
public sealed class NovaVotacaoDoJulgamentoTests
{
    private readonly JulgamentoDeTeste _teste = new(JulgamentoDeTeste.EmpateExigeNovaVotacao);

    public NovaVotacaoDoJulgamentoTests()
    {
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);
    }

    [Fact(DisplayName = "O empate é recusado com os dois caminhos para decidir, e os votos continuam registrados")]
    public void Encerrar_Empate_RecusaEConservaOsVotos()
    {
        Result<VotacaoDoJulgamento> resultado = _teste.Encerrar(_teste.Presidencia);

        DomainError recusa = resultado.Errors.Should().ContainSingle().Which.Error;
        recusa.Code.Should().Be(JulgamentoDeRecursoErrorCodes.VotacaoSemMaioria);
        recusa.Message.Should().Contain("mudar o voto").And.Contain("registrar nova proposta");
        _teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();
        _teste.VotosQueContam.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Quem muda o voto depois do empate forma a maioria que decide")]
    public void Encerrar_DepoisDeMudarOVoto_Decide()
    {
        _teste.Encerrar(_teste.Presidencia).IsFailure.Should().BeTrue();
        _teste.Votar(_teste.Integrante, Favoravel);

        _teste.Encerrar(_teste.Presidencia).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact(DisplayName = "A nova proposta depois do empate tem votação própria, que decide")]
    public void Encerrar_NovaPropostaDepoisDoEmpate_Decide()
    {
        _teste.Encerrar(_teste.Presidencia).IsFailure.Should().BeTrue();
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Desfavoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);

        _teste.Encerrar(_teste.Presidencia).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }
}
