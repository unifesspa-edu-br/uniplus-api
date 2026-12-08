namespace Unifesspa.UniPlus.Regras.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class LeituraDoPredicadoComCondicaoRecusadaTests
{
    private static readonly IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario =
        new Dictionary<string, DescritorDadoCandidato>(StringComparer.Ordinal)
        {
            ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["AZUL"]).Value!,
        };

    [Fact]
    public void LerPredicado_CondicaoMalEscritaEValoresForaDoDominio_ConservaTresPosicoes()
    {
        PredicadoLido lido = EntradaDeRegras.LerPredicado([[Condicao("INVALIDO"), Condicao("IGUAL")], [Condicao("IGUAL")]]);
        FieldError[] recusas = [.. lido.Recusas, .. PredicadoDnfValidador.Validar(lido.ParaAConferencia!, Vocabulario).Errors];

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("[0][1].valor", "PredicadoDnf.ValorForaDoDominio"),
            ("[1][0].valor", "PredicadoDnf.ValorForaDoDominio"));
        lido.Completo.Should().BeNull();
    }

    [Fact]
    public void LerPredicado_ClausulaInteiraRecusada_ConservaPosicaoDaSeguinte()
    {
        PredicadoLido lido = EntradaDeRegras.LerPredicado([[Condicao("INVALIDO")], [Condicao("IGUAL")]]);
        FieldError recusa = PredicadoDnfValidador.Validar(lido.ParaAConferencia!, Vocabulario).Errors.Should().ContainSingle().Which;

        recusa.Field.Should().Be("[1][0].valor");
        lido.Completo.Should().BeNull();
    }

    [Fact]
    public void LerPredicado_UmaCondicaoMalEscrita_MantemRecusaExistente()
    {
        CondicaoPrecondicaoInput entrada = Condicao("INVALIDO");
        PredicadoLido lido = EntradaDeRegras.LerPredicado([[entrada]]);
        Result<PredicadoDnf?> anterior = EntradaDeRegras.Predicado([[entrada]]);

        lido.Recusas.Should().Equal(anterior.Errors);
        FieldError recusa = lido.Recusas.Should().ContainSingle().Which;
        recusa.Field.Should().Be("[0][0].operador");
        recusa.Error.Code.Should().Be("CondicaoDnf.OperadorInvalido");
        recusa.Error.Message.Should().Be("O operador da condição não é reconhecido. Os operadores aceitos são IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE.");
        lido.Completo.Should().BeNull();
    }

    [Fact]
    public void LerPredicado_Posicoes_SaoImutaveisENaoEntramNoJson()
    {
        PredicadoDnf predicado = EntradaDeRegras.LerPredicado([[Condicao("IGUAL")]]).Completo!;
        PredicadoDnf copia = predicado with { };

        ((IList<CondicaoNaPosicao>)predicado.NasPosicoes).IsReadOnly.Should().BeTrue();
        JsonSerializer.Serialize(predicado).Should().NotContain("NasPosicoes");
        copia.Should().Be(predicado);
        copia.GetHashCode().Should().Be(predicado.GetHashCode());
    }

    private static CondicaoPrecondicaoInput Condicao(string operador) =>
        new("COR", operador, JsonSerializer.SerializeToElement("VERDE"));
}
