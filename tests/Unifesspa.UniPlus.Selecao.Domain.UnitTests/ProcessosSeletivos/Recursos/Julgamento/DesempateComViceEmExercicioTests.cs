namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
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
        ApurarComViceEmExercicio(ComVicePresidencia(3), "VF D").Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel));

    [Fact]
    public void Apurar_VotoDoViceSemSubstituirAPresidencia_NaoDesempata() =>
        Apurar(ComVicePresidencia(3), "VF D").Should().Be(new FaltaVotoDaPresidencia());

    [Fact]
    public void Apurar_PresidenciaJaVotouEViceEmExercicio_PrevaleceOVotoDaPresidencia() =>
        ApurarComViceEmExercicio(ComVicePresidencia(4), "PD VF F D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel));

    // O suplente vota pelo lugar da presidência como integrante.
    [Fact]
    public void Apurar_TodosVotaramComSuplenteNoLugarDaPresidencia_DesempataOVice() =>
        ApurarComViceEmExercicio(ComVicePresidencia(4), "F VF D D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel));

    [Fact]
    public void Apurar_SuplenteNoLugarDaPresidenciaComATitularEmExercicio_EsperaOVotoQueDesempata()
    {
        // O primeiro voto é do suplente, pelo lugar da presidência: a designação do voto é a da própria presidência titular.
        IReadOnlyCollection<VotoDoTitular> votos = Votos("F D");
        Guid presidenciaTitularId = votos.First().DesignacaoDoTitularId;

        ContagemDosVotos.Apurar(ComVicePresidencia(3), votos, presidenciaTitularId)
            .Should().Be(new FaltaVotoDaPresidencia());
    }

    [Fact]
    public void Apurar_SemSaberQuemExerceAPresidencia_Recusa()
    {
        RegraDeDeliberacao regra = ComVicePresidencia(3);

        FluentActions.Invoking(() => ContagemDosVotos.Apurar(regra, Votos("PF F"), Guid.Empty))
            .Should().Throw<ArgumentException>();
    }
}
