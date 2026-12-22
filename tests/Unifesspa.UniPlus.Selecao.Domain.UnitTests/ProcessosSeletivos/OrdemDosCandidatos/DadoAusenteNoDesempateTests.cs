namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using static CandidatosDeTeste;

public sealed class DadoAusenteNoDesempateTests
{
    [Fact(DisplayName = "O dado que falta a quem não empata não impede a ordem")]
    public void Ordenar_FaltaDeQuemNaoEmpata_NaoImpede() =>
        Numeros(OrdenacaoDosCandidatos.Ordenar([Pessoa(1, 700), Pessoa(2, 600)], [PorAreas(), PorIdade()])).Should().Equal(1, 2);

    [Fact(DisplayName = "O critério que não chega a ser usado não exige o dado")]
    public void Ordenar_EmpateResolvidoAntes_NaoExigeODadoSeguinte() =>
        Numeros(OrdenacaoDosCandidatos.Ordenar([Completa(1, 700), Completa(2, 800)], [PorAreas(), PorIdade()])).Should().Equal(2, 1);

    [Fact(DisplayName = "As faltas de todas as pessoas empatadas saem juntas, na mesma ordem com a entrada embaralhada")]
    public void Ordenar_VariasFaltas_DevolveTodasNaMesmaOrdem()
    {
        CandidatoNaOferta[] pessoas =
            [Pessoa(1), Completa(2, 800), Completa(3, 800), Pessoa(4).ComAreas(800), Completa(5, 800).NascidaEm(1990, 1, 1), Pessoa(6, 900)];
        (int, int, string?)[] esperadas = [(1, 1, AreaDoEnem.Redacao), (4, 1, AreaDoEnem.Linguagens), (2, 2, null), (3, 2, null)];
        Random sorteio = new(7);
        for (int execucao = 0; execucao < 50; execucao++)
        {
            sorteio.Shuffle(pessoas);
            Faltas(OrdenacaoDosCandidatos.Ordenar(pessoas, [PorAreas(), PorIdade()])).Should().Equal(esperadas);
        }
    }

    [Fact(DisplayName = "A pessoa e a falta em texto não trazem a data de nascimento")]
    public void EmTexto_NaoTrazDadoPessoal()
    {
        CandidatoNaOferta pessoa = Pessoa(1).NascidaEm(1987, 6, 5);
        string falta = ((OrdemImpedida)OrdenacaoDosCandidatos.Ordenar([pessoa, Pessoa(2)], [PorAreas()])).Faltas[0].ToString();

        pessoa.ToString().Should().Be($"Inscrição {Identidade(1)}");
        falta.Should().NotContain("1987");
    }

    private static CandidatoNaOferta Completa(int numero, decimal redacao) => Pessoa(numero).ComAreas(redacao, 700, 600, 500, 400);

    private static IEnumerable<(int Pessoa, int Criterio, string? Area)> Faltas(OrdemDaOferta ordem) =>
        ((OrdemImpedida)ordem).Faltas.Select(static falta => (Numero(falta.InscricaoId), falta.OrdemDoCriterio, falta.AreaDoEnem));
}
