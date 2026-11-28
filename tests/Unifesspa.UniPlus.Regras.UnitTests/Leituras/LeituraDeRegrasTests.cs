namespace Unifesspa.UniPlus.Regras.UnitTests.Leituras;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>As regras do formulário na forma de leitura.</summary>
public sealed class LeituraDeRegrasTests
{
    private static PredicadoDnf PredicadoDoFato(string fato) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(fato, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    [Fact(DisplayName = "O predicado sem cláusula vai à leitura como lista vazia, nunca como ausência")]
    public void ToDto_PredicadoSemClausula_DevolveListaVazia()
    {
        PredicadoDnf semClausula = PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!;

        semClausula.ToDto().Should().BeEmpty();
    }

    [Fact(DisplayName = "A obrigatoriedade QUANDO vai à leitura com o token e o predicado")]
    public void ToDto_ObrigatoriedadeQuando_LevaTokenEPredicado()
    {
        ObrigatoriedadeDto dto = Obrigatoriedade.Quando(PredicadoDoFato("ANTERIOR")).ToDto();

        dto.Tipo.Codigo.Should().Be("QUANDO");
        dto.Predicado.Should().ContainSingle().Which.Should().ContainSingle().Which.Fato.Should().Be("ANTERIOR");
    }

    [Fact(DisplayName = "A obrigatoriedade SEMPRE vai à leitura sem predicado")]
    public void ToDto_ObrigatoriedadeSempre_VaiSemPredicado()
    {
        ObrigatoriedadeDto dto = Obrigatoriedade.Sempre.ToDto();

        dto.Tipo.Codigo.Should().Be("SEMPRE");
        dto.Predicado.Should().BeNull();
    }

    [Fact(DisplayName = "As ocorrências do grupo vão à leitura com o mínimo, o máximo e o candidato entre os membros")]
    public void ToDto_Ocorrencias_LevaOsTresValores()
    {
        new OcorrenciasDoGrupo(1, 5, IncluiCandidato: true).ToDto().Should().Be(new OcorrenciasDoGrupoDto(1, 5, true));
    }

    [Fact(DisplayName = "As regras do campo vão à leitura com a exibição ausente como nula e as restrições na ordem recebida")]
    public void ToDto_RegrasDoCampo_LevaExibicaoNulaERestricoes()
    {
        RestricaoValor faixa = RestricoesDeValor.Faixa(1m, 9m).Value!;
        RegrasDoCampoDto dto = new RegrasDoCampo(null, Obrigatoriedade.Nunca, [faixa], null).ToDto();

        dto.Exibicao.Should().BeNull();
        dto.Impedimento.Should().BeNull();
        dto.Restricoes.Should().ContainSingle().Which.Should().Be(new RestricaoValorDto(CodigoComRotulo<TipoRestricaoValor>.De(TipoRestricaoValor.FaixaNumerica), 1m, 9m, null, null, null, null));
    }
}
