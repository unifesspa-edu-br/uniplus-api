namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;

/// <summary>
/// O vice que substitui a presidência tem um voto só, pela própria vice-presidência, e é ele que desempata, salvo se a
/// presidência titular já votou.
/// </summary>
public sealed class DesempateComViceEmExercicioTests
{
    [Fact]
    public void Apurar_EmpateComViceEmExercicio_PrevaleceOVotoDoVice() =>
        ApurarComViceEmExercicio(ComVicePresidencia(3), "VF D").Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel) { PorDesempate = true });

    [Fact]
    public void Apurar_VotoDoViceSemSubstituirAPresidencia_NaoDesempata() =>
        Apurar(ComVicePresidencia(3), "VF D").Should().Be(new FaltaVotoDaPresidencia());

    [Fact]
    public void Apurar_PresidenciaJaVotouEViceEmExercicio_PrevaleceOVotoDaPresidencia() =>
        ApurarComViceEmExercicio(ComVicePresidencia(4), "PD VF F D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel) { PorDesempate = true });

    [Fact]
    public void Apurar_DoisADoisComAPresidenciaSubstituida_PrevaleceOVotoDoVice() =>
        ApurarComViceEmExercicio(ComVicePresidencia(5), "VF F D D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel) { PorDesempate = true });

    [Fact]
    public void Apurar_SemSaberQuemExerceAPresidencia_Recusa()
    {
        RegraDeDeliberacao regra = ComVicePresidencia(3);

        FluentActions.Invoking(() => ContagemDosVotos.Apurar(regra, Votos("PF F"), Guid.Empty))
            .Should().Throw<ArgumentException>();
    }
}
