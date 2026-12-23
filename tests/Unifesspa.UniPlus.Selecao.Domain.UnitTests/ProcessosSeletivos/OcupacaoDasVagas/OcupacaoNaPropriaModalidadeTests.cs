namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

using static OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>As vagas oferecidas só a quem concorre na modalidade delas.</summary>
public sealed class OcupacaoNaPropriaModalidadeTests
{
    [Fact(DisplayName = "A vaga sem candidato não passa a outra modalidade, mesmo havendo destino no quadro e pessoa sem vaga")]
    public void Ocupar_VagaSemCandidato_FicaSemOcupante()
    {
        OcupacaoConcluida resultado = (OcupacaoConcluida)Ocupar([new("AC", 1, []), new("LB_Q", 2, ["LB_PPI", "AC"])], [], "AC", "AC", "LB_Q");

        Preenchidas(resultado.Preenchidas).Should().Equal((1, "AC", "AC"), (3, "LB_Q", "LB_Q"));
        resultado.SemCandidato.Should().Equal(new Dictionary<string, int> { ["AC"] = 0, ["LB_Q"] = 1 });
    }

    [Fact(DisplayName = "O empate pela última vaga da modalidade para o cálculo, e as modalidades seguintes ficam não calculadas")]
    public void Ocupar_EmpateNaModalidade_Interrompe()
    {
        OcupacaoInterrompidaPorEmpate resultado = (OcupacaoInterrompidaPorEmpate)Ocupar(
            [new("AC", 1, ["LB_Q"]), new("LI_EP", 1, []), new("LB_Q", 2, [])], [2, 3], "AC", "AC LI_EP", "LI_EP", "LB_Q");

        Preenchidas(resultado.Preenchidas).Should().Equal((1, "AC", "AC"));
        resultado.Disputa.Inscricoes.Select(Numero).Should().Equal(2, 3);
        resultado.NaoCalculadas.Should().Equal(new Dictionary<string, int> { ["LB_Q"] = 2 });
    }

    [Fact(DisplayName = "O empate entre pessoas de outra modalidade não impede, porque elas não disputam esta vaga")]
    public void Ocupar_EmpateSoNoDestino_NaoInterrompe() =>
        ((OcupacaoConcluida)Ocupar([new("LB_Q", 1, ["AC"])], [1, 2], "AC", "AC")).SemCandidato.Should().Equal(new Dictionary<string, int> { ["LB_Q"] = 1 });

    private static ResultadoDaOcupacao Ocupar(ModalidadeAOcupar[] modalidades, int[] empatadas, params string[] modalidadesDeCadaPessoa) =>
        OcupacaoNaPropriaModalidade.Ocupar(modalidades, new(
            [.. Enumerable.Range(1, modalidadesDeCadaPessoa.Length).GroupBy(posicao => empatadas.Contains(posicao) ? empatadas[0] : posicao)
                .Select(static grupo => grupo.Select(Identidade).ToArray())],
            Modalidades(modalidadesDeCadaPessoa)));
}
