namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static ListasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas.OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// As duas situações que esperam definição da instituição. Os testes conferem só que a lista não é montada e quem a impediu; não afirmam
/// qual será a definição.
/// </summary>
public sealed class RecusasDaListaDeEsperaTests
{
    [Fact(DisplayName = "Quem tem duas opções e não indicou o curso impede a lista, como 1ª ou como 2ª opção")]
    public void Montar_DuasOpcoesSemIndicacao_Impede()
    {
        Impedida(Esperando("AC"), new("AC", ComoPrimeira(null))).Should().BeEquivalentTo((new[] { 2 }, Array.Empty<int>()));
        Impedida(Esperando("AC"), new("AC", ComoSegunda(null))).Should().BeEquivalentTo((new[] { 2 }, Array.Empty<int>()));
    }

    [Fact(DisplayName = "A lista que reúne pessoas de 1ª e de 2ª opção não é montada, e informa as de 2ª")]
    public void Montar_PessoasDasDuasOpcoes_Impede() =>
        Impedida(new("AC", ComoSegunda(Oferta)), Esperando("AC"), new("AC", ComoPrimeira(Oferta)), new("AC", ComoSegunda(Oferta)))
            .Should().BeEquivalentTo((Array.Empty<int>(), new[] { 1, 4 }));

    [Fact(DisplayName = "As duas situações saem juntas")]
    public void Montar_DuasSituacoes_InformaAsDuas() =>
        Impedida(Esperando("AC"), new("AC", ComoSegunda(Oferta)), new("AC", ComoPrimeira(null)))
            .Should().BeEquivalentTo((new[] { 3 }, new[] { 2 }));

    [Fact(DisplayName = "Quem já tem vaga não impede a lista")]
    public void Montar_SituacaoDeQuemTemVaga_NaoImpede() =>
        Listas(Montar(Vagas(new Linha("AC", 1)), new("AC", ComoPrimeira(null), Classificada: true), new("AC", ComoSegunda(Oferta), Classificada: true), Esperando("AC")))
            .Should().Equal(("AC", "3"));

    [Fact(DisplayName = "A lista só com pessoas de 2ª opção é montada")]
    public void Montar_SoPessoasDeSegundaOpcao_Monta() =>
        Listas(Montar(Vagas(new Linha("AC", 1)), new("AC", ComoSegunda(Oferta)), new("AC", ComoSegunda(Oferta)))).Should().Equal(("AC", "1 2"));

    private static (int[] SemCursoDefinido, int[] DeSegundaOpcao) Impedida(params PessoaDaOrdem[] pessoas)
    {
        ListaDeEsperaImpedida resultado = (ListaDeEsperaImpedida)Montar(Vagas(new Linha("AC", 1)), pessoas);
        return ([.. resultado.SemCursoDefinido.Select(Numero)], [.. resultado.DeSegundaOpcao.Select(Numero)]);
    }
}
