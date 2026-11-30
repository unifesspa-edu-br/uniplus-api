namespace Unifesspa.UniPlus.Regras.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Derivado categórico por regra (Story #927): a união dos códigos que as regras ativas contribuem,
/// indeterminado enquanto uma dependência não se sabe, e a forma que o cadastro da regra recusa.
/// </summary>
public sealed class CalculoDosDadosDerivadosCategoricoTests
{
    private static readonly string[] Dominio = ["AMPLA", "RESERVA", "RESERVA_COM_RENDA"];

    private static readonly DerivacaoDoDado Regras = DerivacaoDoDado.Criar(
        "VAGA",
        [Ancora("AMPLA"), Regra("RESERVA", ("OPTOU", true)), Regra("RESERVA_COM_RENDA", ("OPTOU", true), ("RENDA", true))],
        ["OPTOU", "RENDA"],
        Dominio).Value!;

    private static DadoResolvido Sim => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true));

    private static DadoResolvido Nao => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false));

    [Fact(DisplayName = "A união traz cada código das regras ativas uma vez, com a âncora sempre")]
    public void Uniao_DasRegrasAtivas() =>
        Derivar(("OPTOU", Sim), ("RENDA", Sim)).Should().Equal("AMPLA", "RESERVA", "RESERVA_COM_RENDA");

    [Fact(DisplayName = "Dependência não aplicável não bloqueia: a cláusula que a cita não contribui")]
    public void NaoAplicavel_NaoContribui() =>
        Derivar(("OPTOU", Sim), ("RENDA", DadoResolvido.NaoAplicavel())).Should().Equal("AMPLA", "RESERVA");

    [Fact(DisplayName = "Dependência indeterminada torna o derivado indeterminado")]
    public void DependenciaIndeterminada_Indeterminado() =>
        CalculoDosDadosDerivados.Derivar(Regras, Dados(("OPTOU", Sim), ("RENDA", DadoResolvido.Indeterminado()))).Estado
            .Should().Be(EstadoDado.Indeterminado, "um dependente que não se sabe bloqueia o derivado inteiro");

    [Fact(DisplayName = "Dependência ausente torna o derivado indeterminado")]
    public void DependenciaAusente_Indeterminado() =>
        CalculoDosDadosDerivados.Derivar(Regras, Dados(("OPTOU", Nao))).Estado.Should().Be(EstadoDado.Indeterminado);

    [Fact(DisplayName = "Dependente resolvido com valor de tipo incoerente torna o derivado indeterminado")]
    public void TipoIncoerente_Indeterminado() =>
        CalculoDosDadosDerivados.Derivar(Regras, Dados(("OPTOU", DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("SIM"))), ("RENDA", Nao))).Estado
            .Should().Be(EstadoDado.Indeterminado, "um valor de tipo incoerente não torna a regra inativa");

    [Fact(DisplayName = "Código contribuído fora do domínio é recusado no cadastro")]
    public void ContribuiForaDoDominio_Recusado()
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar("VAGA", [Ancora("OUTRA")], [], Dominio);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio);
    }

    [Fact(DisplayName = "Derivação sem nenhuma regra é recusada")]
    public void Criar_SemNenhumaRegra_RecusaComSemRegras()
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar("VAGA", [], [], Dominio);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DerivacaoDoDadoErrorCodes.SemRegras);
    }

    [Theory(DisplayName = "As dependências declaradas são exatamente os dados citados")]
    [InlineData("OPTOU", "RENDA")]
    [InlineData("OPTOU")]
    public void DependenciasIncoerentes_Recusadas(params string[] declaradas)
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar(
            "VAGA", [Regra("RESERVA", ("OPTOU", true)), Regra("RESERVA_COM_RENDA", ("CONCORRER", true))], declaradas, Dominio);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DerivacaoDoDadoErrorCodes.DependenciasIncoerentes);
    }

    [Fact(DisplayName = "Derivação que cita o próprio dado é recusada")]
    public void Autorreferente_Recusada()
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar("VAGA", [Regra("AMPLA", ("VAGA", true))], ["VAGA"], Dominio);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DerivacaoDoDadoErrorCodes.DerivacaoAutorreferente);
    }

    private static string[] Derivar(params (string Dado, DadoResolvido Estado)[] dados)
    {
        ResultadoDerivacao resultado = CalculoDosDadosDerivados.Derivar(Regras, Dados(dados));
        resultado.Estado.Should().Be(EstadoDado.Resolvido);
        return [.. resultado.Valores.Order(StringComparer.Ordinal)];
    }

    private static Dictionary<string, DadoResolvido> Dados(params (string Dado, DadoResolvido Estado)[] dados) =>
        dados.ToDictionary(static f => f.Dado, static f => f.Estado, StringComparer.Ordinal);

    private static RegraDerivacao Ancora(string contribui) =>
        RegraDerivacao.Criar(PredicadoDnf.SemClausula, contribui).Value!;

    private static RegraDerivacao Regra(string contribui, params (string Dado, bool Valor)[] atomos) =>
        RegraDerivacao.Criar(
            PredicadoDnf.CriarDeCondicoesAgrupadas([.. atomos.Select(static a => (0, CondicaoDnf.Criar(
                a.Dado, Operador.Igual, JsonSerializer.SerializeToElement(a.Valor)).Value!))]).Value!,
            contribui).Value!;
}
