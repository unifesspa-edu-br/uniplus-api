namespace Unifesspa.UniPlus.Regras.UnitTests.Leituras;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>As regras do formulário na forma de leitura, com o operador no sentido da quantidade de valores do dado, e a forma de entrada.</summary>
public sealed class LeituraDeRegrasTests
{
    private static readonly QuantidadesDosDadosCitados Quantidades = new(new Dictionary<string, QuantidadeDeValores>
    {
        ["ANTERIOR"] = QuantidadeDeValores.ValorUnico,
        ["CONJUNTO"] = QuantidadeDeValores.VariosValores,
    });

    private static PredicadoDnf PredicadoDoFato(string fato) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(fato, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    [Fact(DisplayName = "O predicado sem cláusula vai à leitura como lista vazia, nunca como ausência")]
    public void ToDto_PredicadoSemClausula_DevolveListaVazia()
    {
        PredicadoDnf semClausula = PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!;

        semClausula.ToDto(Quantidades).Should().BeEmpty();
    }

    [Fact(DisplayName = "A obrigatoriedade QUANDO vai à leitura com o token e o predicado")]
    public void ToDto_ObrigatoriedadeQuando_LevaTokenEPredicado()
    {
        ObrigatoriedadeDto dto = Obrigatoriedade.Quando(PredicadoDoFato("ANTERIOR")).ToDto(Quantidades);

        dto.Tipo.Codigo.Should().Be("QUANDO");
        dto.Predicado.Should().ContainSingle().Which.Should().ContainSingle().Which.Fato.Should().Be("ANTERIOR");
    }

    [Fact(DisplayName = "A obrigatoriedade SEMPRE vai à leitura sem predicado")]
    public void ToDto_ObrigatoriedadeSempre_VaiSemPredicado()
    {
        ObrigatoriedadeDto dto = Obrigatoriedade.Sempre.ToDto(Quantidades);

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
        RegrasDoCampoDto dto = new RegrasDoCampo(null, Obrigatoriedade.Nunca, [faixa], null).ToDto(Quantidades);

        dto.Exibicao.Should().BeNull();
        dto.Impedimento.Should().BeNull();
        dto.Restricoes.Should().ContainSingle().Which.Should().Be(new RestricaoValorDto(CodigoComRotulo<TipoRestricaoValor>.De(TipoRestricaoValor.FaixaNumerica), 1m, 9m, null, null, null, null));
    }

    [Theory(DisplayName = "O operador da condição vai à leitura com o código e o rótulo no sentido da quantidade de valores do dado")]
    [InlineData("ANTERIOR", QuantidadeDeValores.ValorUnico)]
    [InlineData("CONJUNTO", QuantidadeDeValores.VariosValores)]
    public void ToDto_Predicado_LevaOOperadorComRotuloDoSentidoDoDado(string fato, QuantidadeDeValores quantidade)
    {
        CondicaoPrecondicaoDto condicao = PredicadoDoFato(fato).ToDto(Quantidades).Single().Single();

        condicao.Operador.Should().Be(OperadoresDoFato.ComRotulo(Operador.Igual, quantidade));
    }

    [Fact(DisplayName = "A condição sobre dado sem quantidade conhecida é defeito de quem monta a leitura")]
    public void ToDto_DadoSemQuantidade_Recusa() =>
        FluentActions.Invoking(() => PredicadoDoFato("DESCONHECIDO").ToDto(Quantidades))
            .Should().Throw<InvalidOperationException>();

    [Fact(DisplayName = "O predicado vai à entrada com o fato, o código do operador e o valor")]
    public void ParaEntrada_Predicado_LevaFatoOperadorEValor()
    {
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? entrada = EntradaDeRegras.ParaEntrada(PredicadoDoFato("ANTERIOR"));

        entrada.Should().ContainSingle().Which.Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new { Fato = "ANTERIOR", Operador = "IGUAL" });
    }

    [Fact(DisplayName = "O predicado nulo continua nulo na entrada")]
    public void ParaEntrada_PredicadoNulo_ContinuaNulo() =>
        EntradaDeRegras.ParaEntrada((PredicadoDnf?)null).Should().BeNull();

    [Fact(DisplayName = "O impedimento vai à entrada com a condição e a mensagem; o ausente continua ausente")]
    public void ParaEntrada_Impedimento_LevaCondicaoEMensagem()
    {
        Impedimento impedimento = new(PredicadoDoFato("ANTERIOR"), "Não pode se inscrever.");

        ImpedimentoInput? entrada = EntradaDeRegras.ParaEntrada(impedimento);

        entrada!.Mensagem.Should().Be("Não pode se inscrever.");
        entrada.Quando.Should().ContainSingle();
        EntradaDeRegras.ParaEntrada((Impedimento?)null).Should().BeNull();
    }
}
