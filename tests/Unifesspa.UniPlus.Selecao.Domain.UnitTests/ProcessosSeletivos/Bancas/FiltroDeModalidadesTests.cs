namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Xunit;

public sealed class FiltroDeModalidadesTests
{
    private static readonly FiltroDeModalidades Conhecido = FiltroDeModalidades.De(true, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())]);

    [Fact]
    public void Atende_DeclaracaoAusente_NaoAtende() => FiltroDeModalidades.Ausente.Atende("AC").Should().BeFalse();

    [Fact]
    public void MesmaCompetencia_DuasDeclaracoesAusentes_NaoComprovaIgualdade() =>
        FiltroDeModalidades.Ausente.MesmaCompetencia(FiltroDeModalidades.Ausente).Should().BeFalse();

    [Fact]
    public void EmComumCom_DeclaracaoAusente_NaoComprovaSobreposicao()
    {
        FiltroDeModalidades.Ausente.EmComumCom(Conhecido).Should().BeEmpty();
        Conhecido.EmComumCom(FiltroDeModalidades.Ausente).Should().BeEmpty();
        FiltroDeModalidades.Ausente.EmComumCom(FiltroDeModalidades.Ausente).Should().BeEmpty();
    }
}
