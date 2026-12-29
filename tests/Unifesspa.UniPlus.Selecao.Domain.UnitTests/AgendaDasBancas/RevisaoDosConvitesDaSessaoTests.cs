namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class RevisaoDosConvitesDaSessaoTests
{
    private static readonly EstadoDesejadoDosConvites Marcada = new(1, 0, SituacaoDaSessaoParaConvites.Agendada, Guid.CreateVersion7());

    [Fact]
    public void Atualizar_ReentregaEAvisoAntigo_ConservaARevisaoAtual()
    {
        RevisaoDosConvitesDaSessao revisao = NovaEntrevista();
        revisao.Atualizar(0, Marcada).Should().Be(1);
        EstadoDesejadoDosConvites outraComposicao = Marcada with { RevisaoDosConvidados = 2 };

        revisao.Atualizar(1, outraComposicao).Should().Be(2);
        revisao.Atualizar(2, outraComposicao).Should().Be(2);
        revisao.Atualizar(1, Marcada).Should().BeNull();
        revisao.Atualizar(2, Marcada).Should().BeNull();
        (revisao.Numero, revisao.RevisaoDosConvidados).Should().Be((2L, 2L));
    }

    [Fact]
    public void Atualizar_RemarcacaoECancelamentoDosConvites_AvancaSemTrocarAIdentidade()
    {
        RevisaoDosConvitesDaSessao revisao = NovaEntrevista();
        Guid sessaoId = revisao.SessaoId;
        EstadoDesejadoDosConvites remarcada = Marcada with { NumeroDaRemarcacao = 1 };
        revisao.Atualizar(0, Marcada).Should().Be(1);
        revisao.Atualizar(1, remarcada).Should().Be(2);

        revisao.Atualizar(2, remarcada with { Situacao = SituacaoDaSessaoParaConvites.SemParticipantes, ParticipacaoDaEntrevistaId = null })
            .Should().Be(3);
        (revisao.SessaoId, revisao.NumeroDaRemarcacao, revisao.Situacao, revisao.ParticipacaoDaEntrevistaId)
            .Should().Be((sessaoId, 1, SituacaoDaSessaoParaConvites.SemParticipantes, null));
    }

    private static RevisaoDosConvitesDaSessao NovaEntrevista() =>
        RevisaoDosConvitesDaSessao.Iniciar(Guid.CreateVersion7(), FinalidadeDosConvitesDaSessao.Entrevista);
}
