namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Quando o grupo repetível aparece e quando é obrigatório (UNI-REQ-0146).</summary>
public sealed class ExibicaoEObrigatoriedadeTests
{
    [Fact(DisplayName = "A obrigatoriedade é obrigatória para o grupo existir")]
    public void Construtor_ObrigatoriedadeNula_Recusa() =>
        FluentActions.Invoking(static () => new ExibicaoEObrigatoriedade(null, null!)).Should().Throw<ArgumentNullException>();

    [Fact(DisplayName = "Os dados citados pela exibição e pela obrigatoriedade saem uma vez só")]
    public void DadosCitados_ExibicaoEObrigatoriedadeCitandoOMesmoDado_SemRepeticao()
    {
        ExibicaoEObrigatoriedade regras = new(Predicado("COR_RACA"), Obrigatoriedade.Quando(Predicado("COR_RACA", "RENDA")));

        regras.DadosCitados.Should().BeEquivalentTo(["COR_RACA", "RENDA"]);
    }

    [Fact(DisplayName = "Sem exibição nem predicado de obrigatoriedade, o grupo não cita dado nem tem condição")]
    public void DadosCitados_SempreEmNunca_Vazio()
    {
        ExibicaoEObrigatoriedade regras = new(null, Obrigatoriedade.Nunca);

        regras.DadosCitados.Should().BeEmpty();
        regras.Condicoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Para conferir a forma, a obrigatoriedade ausente ou recusada vale Nunca e a exibição lida é mantida")]
    public void ParaConferirAForma_ObrigatoriedadeAusente_ValeNuncaEMantemAExibicao()
    {
        PredicadoDnf exibicao = Predicado("COR_RACA");

        ExibicaoEObrigatoriedade regras = ExibicaoEObrigatoriedade.ParaConferirAForma(exibicao, null);

        regras.Exibicao.Should().BeSameAs(exibicao);
        regras.Obrigatoriedade.Should().Be(Obrigatoriedade.Nunca);
    }

    [Fact(DisplayName = "Para conferir a forma, a obrigatoriedade lida é mantida e a exibição ausente fica ausente")]
    public void ParaConferirAForma_ObrigatoriedadeLida_Mantida()
    {
        Obrigatoriedade obrigatoriedade = Obrigatoriedade.Quando(Predicado("RENDA"));

        ExibicaoEObrigatoriedade regras = ExibicaoEObrigatoriedade.ParaConferirAForma(null, obrigatoriedade);

        regras.Exibicao.Should().BeNull();
        regras.Obrigatoriedade.Should().BeSameAs(obrigatoriedade);
    }

    [Fact(DisplayName = "As condições são as da exibição seguidas das do predicado de obrigatoriedade")]
    public void Condicoes_ExibicaoEObrigatoriedade_NaOrdemDasRegras()
    {
        ExibicaoEObrigatoriedade regras = new(Predicado("COR_RACA"), Obrigatoriedade.Quando(Predicado("RENDA")));

        regras.Condicoes.Select(static c => c.Dado).Should().Equal("COR_RACA", "RENDA");
    }

    private static PredicadoDnf Predicado(params string[] dados) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [.. dados.Select(static dado => (0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!))]).Value!;
}
