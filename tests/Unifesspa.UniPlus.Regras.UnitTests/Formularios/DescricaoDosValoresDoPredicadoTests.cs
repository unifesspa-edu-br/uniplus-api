namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DescricaoDosValoresDoPredicadoTests
{
    [Fact]
    public void Validar_ValorNaoOfertadoComDescricao_NomeiaValor()
    {
        Result resultado = Validar(Operador.Igual, "AC_PCD", Descricoes());
        resultado.Error!.Message.Should().Be("O valor 'AC_PCD — Ampla concorrência, pessoa com deficiência' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    [Fact]
    public void Validar_VariosValoresNaoOfertados_ListaTodosNaMesmaRecusa()
    {
        Result resultado = Validar(Operador.AlgumDe, new[] { "AC", "AC_PCD", "LB_PCD" }, Descricoes());
        resultado.Errors.Should().ContainSingle();
        resultado.Error!.Message.Should().Be("Os valores 'AC_PCD — Ampla concorrência, pessoa com deficiência', 'LB_PCD' da condição sobre 'MODALIDADE' não estão entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    [Theory]
    [InlineData(Operador.AlgumDe)]
    [InlineData(Operador.NenhumDe)]
    public void Validar_ListaComUmValorNaoOfertado_UsaMensagemSingular(Operador operador)
    {
        Result resultado = Validar(operador, new[] { "AC", "AC_PCD" }, Descricoes());
        resultado.Error!.Message.Should().Be("O valor 'AC_PCD — Ampla concorrência, pessoa com deficiência' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    [Fact]
    public void Validar_NenhumDeComVariosValoresNaoOfertados_ListaTodos()
    {
        Result resultado = Validar(Operador.NenhumDe, new[] { "AC_PCD", "LB_PCD" }, Descricoes());
        resultado.Error!.Message.Should().StartWith("Os valores 'AC_PCD — Ampla concorrência, pessoa com deficiência', 'LB_PCD' da condição sobre 'MODALIDADE' não estão");
    }

    [Fact]
    public void Validar_ValorSemDescricao_UsaCodigo()
    {
        Validar(Operador.Igual, "LB_PCD", Descricoes()).Error!.Message.Should().Contain("'LB_PCD'");
    }

    private static Dictionary<string, string> Descricoes() => new(StringComparer.Ordinal)
    {
        ["AC_PCD"] = "AC_PCD — Ampla concorrência, pessoa com deficiência",
    };

    private static Result Validar(Operador operador, object valor, IReadOnlyDictionary<string, string> descricoes)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("MODALIDADE", operador, JsonSerializer.SerializeToElement(valor)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal)
        {
            ["MODALIDADE"] = DescritorDadoCandidato.Criar("MODALIDADE", TipoDominioDado.CategoricoDinamico, null).Value!,
        };
        Dictionary<string, DominioDeValores> dominios = new(StringComparer.Ordinal)
        {
            ["MODALIDADE"] = DominioDeValores.OfertadoPeloProcesso(["AC"], descricoes),
        };
        return PredicadoDnfValidador.Validar(predicado, vocabulario, null, dominios);
    }
}
