namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class VersaoDoCalculoDaClassificacaoTests
{
    private const int SemVaga = 105;
    private const int Eliminada = 106;

    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    // Os resumos do mesmo processo em cada versão do cálculo. Quando o cálculo muda, a versão sobe e entra uma linha nova: as anteriores
    // não se alteram, porque há cálculos registrados com elas.
    private static readonly Dictionary<int, (string Concluido, string Interrompido)> ResumosPorVersao = new()
    {
        [1] = ("7e7899dc2e79941ac41dc1d0ff935d4697c4d330ffaed15ee94631419be01e0a", "c60045d50bfb9136573ea2dea5c75817fcef60ee8bf3c664e4636a816355352d"),
    };

    [Fact(DisplayName = "O mesmo processo dá sempre o mesmo resultado na mesma versão do cálculo: mudar o cálculo exige subir a versão")]
    public void Atual_ProcessoConhecido_MantemOResultado()
    {
        ClassificacaoCalculada concluida = Classificar(nascimentoDaSemVaga: new(2002, 1, 1));
        ClassificacaoCalculada interrompida = Classificar(nascimentoDaSemVaga: MesmoDia);

        concluida.Should().BeOfType<ClassificacaoConcluida>();
        interrompida.Should().BeOfType<ClassificacaoInterrompidaPorEmpate>();
        (ResumoDoResultado.De(concluida), ResumoDoResultado.De(interrompida)).Should().Be(ResumosPorVersao[VersaoDoCalculoDaClassificacao.Atual]);
    }

    /// <summary>
    /// Usa o Fator, a escolha entre edições do ENEM, as eliminações, o desempate por área e por idade, o remanejamento e a lista de espera.
    /// Helena disputa a última vaga com quem tem a mesma nota: só a data de nascimento as separa.
    /// </summary>
    private static ClassificacaoCalculada Classificar(DateOnly nascimentoDaSemVaga)
    {
        VagasDeclaradas vagas = ComFator(OfertasDeTeste.Vagas([new("AC", 2), new("LI_EP", 1), new("LB_Q", 1, "LI_EP", "AC")]));
        return ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), vagas),
        [
            Pessoa(Leandro, ComNota(700.019m)).PedindoOFator(),
            Pessoa(Fernanda, ComRedacao(380m, 900m, 2024), ComNota(800m)).Concorrendo("AC LI_EP"),
            Pessoa(Marlene, ComRedacao(750m, 750m, 2024), ComRedacao(790m, 740m)).Concorrendo("AC LI_EP"),
            Pessoa(Helena, ComNota(720m)).NascidaEm(MesmoDia).Concorrendo("AC LI_EP"),
            Pessoa(SemVaga, ComNota(720m)).NascidaEm(nascimentoDaSemVaga).Concorrendo("AC LI_EP"),
            Pessoa(Eliminada, FaltandoARedacao(2024), SemResultado()),
        ]).Should().BeAssignableTo<ClassificacaoCalculada>().Which;
    }
}
