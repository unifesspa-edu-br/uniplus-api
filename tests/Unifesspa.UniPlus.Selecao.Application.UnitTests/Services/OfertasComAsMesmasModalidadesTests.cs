namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.OfertasComCotaDeTeste;

/// <summary>Quais inscrições de uma versão têm as mesmas modalidades nas opções de curso, e por isso o mesmo contexto.</summary>
public sealed class OfertasComAsMesmasModalidadesTests
{
    private static readonly Guid Enfermagem = Guid.CreateVersion7();
    private static readonly Guid Medicina = Guid.CreateVersion7();
    private static readonly Guid Letras = Guid.CreateVersion7();
    private static readonly Guid ForaDaVersao = Guid.CreateVersion7();

    [Fact(DisplayName = "Cursos com as mesmas modalidades valem um pelo outro, na 1ª e na 2ª opção")]
    public void MesmasModalidades_MesmoConjunto()
    {
        Das(Enfermagem, null).Should().Be(Das(Medicina, null));
        Das(Enfermagem, Letras).Should().Be(Das(Medicina, Letras));
        Das(Enfermagem, Medicina).Should().Be(Das(Medicina, Enfermagem));
    }

    [Fact(DisplayName = "Modalidades diferentes, ou as mesmas em opções trocadas, são combinações diferentes")]
    public void ModalidadesDiferentes_ConjuntosDiferentes() =>
        new[] { Das(Enfermagem, null), Das(Letras, null), Das(Enfermagem, Letras), Das(Letras, Enfermagem) }.Should().OnlyHaveUniqueItems();

    [Fact(DisplayName = "A 2ª opção com as mesmas modalidades da 1ª continua sendo 2ª opção; a igual à 1ª, a desconhecida e a que a versão não admite, não")]
    public void SegundaOpcao_SoContaAAdmitida()
    {
        Das(Enfermagem, Medicina).Should().NotBe(Das(Enfermagem, null));
        Das(Enfermagem, Enfermagem).Should().Be(Das(Enfermagem, null));
        Das(Enfermagem, ForaDaVersao).Should().Be(Das(Enfermagem, null));
        Das(Enfermagem, Letras, opcoesDeCurso: 1).Should().Be(Das(Enfermagem, null, opcoesDeCurso: 1));
    }

    [Fact(DisplayName = "Sem 1ª opção na versão, a combinação é própria e a 2ª opção não conta")]
    public void SemPrimeiraNaVersao_CombinacaoPropria()
    {
        ModalidadesDasOpcoes semEscolha = Das(null, null);

        Das(ForaDaVersao, null).Should().Be(semEscolha);
        Das(ForaDaVersao, Letras).Should().Be(semEscolha);
        Das(null, Letras).Should().Be(semEscolha);
        new[] { Das(Enfermagem, null), Das(Medicina, null), Das(Letras, null) }.Should().NotContain(semEscolha);
    }

    [Fact(DisplayName = "Numa versão de um curso só, a oferta desconhecida continua separada da oferta do curso")]
    public void VersaoDeUmCursoSo_DesconhecidaSeparada()
    {
        OfertasComAsMesmasModalidades ofertas = new(CenarioDasInscricoesEmVariosCursos.Configuracao(2, Oferta(Letras, 10, Ampla)));

        ofertas.ModalidadesDe(Inscricao(ForaDaVersao, null)).Should().NotBe(ofertas.ModalidadesDe(Inscricao(Letras, null)));
    }

    private static ModalidadesDasOpcoes Das(Guid? primeira, Guid? segunda, int opcoesDeCurso = 2) =>
        new OfertasComAsMesmasModalidades(CenarioDasInscricoesEmVariosCursos.Configuracao(opcoesDeCurso,
            Oferta(Enfermagem, 10, Ampla, CotaDaLei), Oferta(Letras, 20, Ampla), Oferta(Medicina, 3, CotaDaLei, Ampla))).ModalidadesDe(Inscricao(primeira, segunda));

    private static InscricaoNaVersaoFixada Inscricao(Guid? primeira, Guid? segunda) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), primeira, segunda, null);
}
