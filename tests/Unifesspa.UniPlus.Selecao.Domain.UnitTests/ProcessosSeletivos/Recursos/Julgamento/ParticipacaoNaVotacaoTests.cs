namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.FuncaoNaBanca;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que a consulta diz a cada pessoa da banca: a função dela, o voto que deu e se pode votar.</summary>
public sealed class ParticipacaoNaVotacaoTests
{
    private readonly JulgamentoDeTeste _teste = new();

    [Fact(DisplayName = "Sem proposta, a pessoa tem função e não pode votar")]
    public void SemProposta_NaoPodeVotar() =>
        _teste.Participacao(_teste.Integrante).Should().Be(new ParticipacaoNaVotacao(Integrante, null, PodeVotar: false));

    [Theory(DisplayName = "Com a votação aberta, quem tem lugar vota e pode mudar o próprio voto")]
    [InlineData(null)]
    [InlineData(Favoravel)]
    [InlineData(Desfavoravel)]
    public void VotacaoAberta_PodeVotarEMudarOVoto(SentidoDoMotivo? voto)
    {
        _teste.Propor();
        if (voto is not null) { _teste.Votar(_teste.Integrante, voto).IsSuccess.Should().BeTrue(); }

        _teste.Participacao(_teste.Integrante).Should().Be(new ParticipacaoNaVotacao(Integrante, voto, PodeVotar: true));
    }

    [Fact(DisplayName = "Antes do fim do prazo de recurso ninguém pode votar")]
    public void AntesDoFimDoPrazo_NaoPodeVotar()
    {
        _teste.Propor();

        _teste.Participacao(_teste.Integrante, dia: 0).PodeVotar.Should().BeFalse();
    }

    [Fact(DisplayName = "Com um titular a designar, a banca está incompleta e ninguém pode votar")]
    public void BancaIncompleta_NaoPodeVotar()
    {
        _teste.Propor();
        _teste.Banca.Revogar(_teste.Vice, 1);

        _teste.Participacao(_teste.Integrante).PodeVotar.Should().BeFalse();
    }

    [Fact(DisplayName = "Depois do encerramento a pessoa vê o próprio voto e não pode mudá-lo")]
    public void Encerrada_MostraOVotoSemPoderMudar()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);

        _teste.Participacao(_teste.Integrante).Should().Be(new ParticipacaoNaVotacao(Integrante, Favoravel, PodeVotar: false));
    }

    [Fact(DisplayName = "O voto de uma proposta não aparece na seguinte")]
    public void NovaProposta_SemVoto()
    {
        _teste.Propor();
        _teste.Votar(_teste.Integrante, Favoravel);

        _teste.Propor();

        _teste.Participacao(_teste.Integrante).Should().Be(new ParticipacaoNaVotacao(Integrante, null, PodeVotar: true));
    }

    [Fact(DisplayName = "O vice que vota pelo lugar da presidência aparece nessa função, e a titular que volta não pode votar")]
    public void VicePeloLugarDaPresidencia_MostraAFuncaoDoVoto()
    {
        _teste.Propor();
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel, dia: 2);

        _teste.Participacao(_teste.Vice, dia: 4).Should().Be(new ParticipacaoNaVotacao(Presidencia, null, PodeVotar: true));
        _teste.Votar(_teste.Vice, Desfavoravel, dia: 4);

        _teste.Participacao(_teste.Vice, dia: 7).Should().Be(new ParticipacaoNaVotacao(Presidencia, Desfavoravel, PodeVotar: false));
        _teste.Participacao(_teste.Presidencia, dia: 7).Should().Be(new ParticipacaoNaVotacao(Presidencia, null, PodeVotar: false));
    }
}
