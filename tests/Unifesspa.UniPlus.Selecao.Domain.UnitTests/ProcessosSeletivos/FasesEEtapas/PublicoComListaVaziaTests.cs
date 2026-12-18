namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PublicoComListaVaziaTests
{
    [Theory]
    [InlineData(Operador.NenhumDe, false)]
    [InlineData(Operador.AlgumDe, true)]
    public void Calcular_ListaVaziaEmDadoDinamico_AvaliaOperador(Operador operador, bool impossivel)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("OUTRO", operador, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        PublicoDeModalidadesDaEtapa.Calcular(predicado, ["AC"], "MODALIDADE", Catalogo()).Impossivel.Should().Be(impossivel);
    }

    private static Dictionary<string, DadoDoCandidatoCitado> Catalogo() => new(StringComparer.Ordinal)
    {
        ["OUTRO"] = Dado("OUTRO"),
        ["MODALIDADE"] = Dado("MODALIDADE"),
    };

    private static DadoDoCandidatoCitado Dado(string codigo) => new(
        new DadoDoCatalogo(codigo, codigo, TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, OrigemDado.Calculado, "",
            FonteValoresDado.Modalidade, EscopoDado.Candidato, true, [], true),
        new CopiaDoItemNoCatalogo(OrigemValoresColeta.Catalogo, null, "", "", "", "", null));
}
