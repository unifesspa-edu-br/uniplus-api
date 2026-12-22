namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using static OfertasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>As pessoas empatadas sem critério que as separe: o cálculo não escolhe nenhuma quando as vagas não bastam para todas.</summary>
public sealed class EmpateNaOcupacaoTests
{
    [Fact(DisplayName = "Quando cabem todas as pessoas empatadas, todas ocupam vaga e o cálculo segue")]
    public void Ocupar_EmpatadasQueCabem_OcupamTodas()
    {
        ResultadoDaOcupacao resultado = Ocupar(Vagas(new Linha("AC", 3), new Linha("LI_EP", 1)), [2, 3], ["AC", "AC", "AC LI_EP", "AC LI_EP"]);

        Preenchidas(((OcupacaoConcluida)resultado).Preenchidas)
            .Should().Equal((1, "AC", "AC"), (2, "AC", "AC"), (3, "AC", "AC"), (4, "LI_EP", "LI_EP"));
    }

    [Fact(DisplayName = "Quando não cabem todas, ninguém é escolhido e as modalidades seguintes ficam não calculadas")]
    public void Ocupar_EmpatadasQueNaoCabem_InterrompeSemEscolher()
    {
        OcupacaoInterrompidaPorEmpate resultado = Interrompida(
            Ocupar(Vagas(new("LB_Q", 1), new("AC", 2), new("LI_EP", 4), new("AC_PCD", 2)), [2, 3], ["AC", "AC LI_EP", "AC", "AC LI_EP"]));

        Preenchidas(resultado.Preenchidas).Should().Equal((1, "AC", "AC"));
        Disputa(resultado).Should().BeEquivalentTo(("AC", "AC", 1, new[] { 2, 3 }));
        resultado.SemCandidato.Should().Equal(new Dictionary<string, int> { ["LB_Q"] = 1 });
        resultado.NaoCalculadas.Should().Equal(new Dictionary<string, int> { ["LI_EP"] = 4, ["AC_PCD"] = 2 });
    }

    [Fact(DisplayName = "O empate dentro da vaga remanejada diz a modalidade da vaga e a utilizada")]
    public void Ocupar_EmpateNaVagaRemanejada_InformaAsDuasModalidades()
    {
        OcupacaoInterrompidaPorEmpate resultado = Interrompida(
            Ocupar(Vagas(new("LB_Q", 3, "LB_PPI", "AC"), new("LB_PPI", 5), new("AC", 1)), [2, 3, 4], ["LB_Q", "LB_PPI", "LB_PPI", "LB_PPI"]));

        Preenchidas(resultado.Preenchidas).Should().Equal((1, "LB_Q", "LB_Q"));
        Disputa(resultado).Should().BeEquivalentTo(("LB_Q", "LB_PPI", 2, new[] { 2, 3, 4 }));
        resultado.SemCandidato.Should().BeEmpty();
    }

    [Fact(DisplayName = "O empate que só aparece numa modalidade seguinte mantém as vagas já preenchidas")]
    public void Ocupar_EmpateNumaModalidadeSeguinte_MantemAsAnteriores()
    {
        OcupacaoInterrompidaPorEmpate resultado = Interrompida(
            Ocupar(Vagas(new("AC", 1), new("LI_EP", 1), new("LB_EP", 1)), [2, 3], ["AC", "AC LI_EP", "AC LI_EP"]));

        Preenchidas(resultado.Preenchidas).Should().Equal((1, "AC", "AC"));
        Disputa(resultado).Should().BeEquivalentTo(("LI_EP", "LI_EP", 1, new[] { 2, 3 }));
        resultado.NaoCalculadas.Should().Equal(new Dictionary<string, int> { ["LB_EP"] = 1 });
    }

    [Fact(DisplayName = "O empate não impede quando só uma das pessoas concorre na modalidade")]
    public void Ocupar_SoUmaDasEmpatadasConcorre_OcupaAVaga() =>
        Preenchidas(((OcupacaoConcluida)Ocupar(Vagas(new Linha("LB_Q", 1), new Linha("AC", 1)), [1, 2], ["AC", "AC LB_Q"])).Preenchidas)
            .Should().Equal((2, "LB_Q", "LB_Q"), (1, "AC", "AC"));

    [Fact(DisplayName = "O empate depois de esgotadas as vagas não interrompe o cálculo")]
    public void Ocupar_EmpateDepoisDasVagasPreenchidas_Termina() =>
        Ocupar(Vagas(new Linha("AC", 1)), [2, 3], ["AC", "AC", "AC"]).Should().BeOfType<OcupacaoConcluida>();

    private static OcupacaoInterrompidaPorEmpate Interrompida(ResultadoDaOcupacao resultado) => (OcupacaoInterrompidaPorEmpate)resultado;

    private static (string, string, int, int[]) Disputa(OcupacaoInterrompidaPorEmpate resultado) => (resultado.Disputa.ModalidadeDaVaga,
        resultado.Disputa.ModalidadeUtilizada, resultado.Disputa.Vagas, [.. resultado.Disputa.Inscricoes.Select(Numero)]);
}
