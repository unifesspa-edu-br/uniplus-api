namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static ListasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas.OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Quem tem duas opções de curso e não indicou em qual quer esperar impede a lista: o sistema não escolhe por essa pessoa.</summary>
public sealed class RecusasDaListaDeEsperaTests
{
    [Fact(DisplayName = "Quem tem duas opções e não indicou o curso impede a lista, como 1ª ou como 2ª opção")]
    public void Montar_DuasOpcoesSemIndicacao_Impede()
    {
        Impedida(Esperando("AC"), new("AC", ComoPrimeira(null))).Should().Equal(2);
        Impedida(Esperando("AC"), new("AC", ComoSegunda(null))).Should().Equal(2);
    }

    [Fact(DisplayName = "Quem já tem vaga não impede a lista")]
    public void Montar_SituacaoDeQuemTemVaga_NaoImpede() =>
        Listas(Montar(Vagas(new Linha("AC", 1)), new("AC", ComoPrimeira(null), Classificada: true), new("AC", ComoSegunda(Oferta), Classificada: true), Esperando("AC")))
            .Should().Equal(("AC", "3"));

    private static IEnumerable<int> Impedida(params PessoaDaOrdem[] pessoas)
    {
        ListaDeEsperaImpedida resultado = (ListaDeEsperaImpedida)Montar(Vagas(new Linha("AC", 1)), pessoas);
        return resultado.SemCursoDefinido.Select(Numero);
    }
}
