namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O agregado sobre o grupo repetível (UNI-REQ-0146, UNI-REQ-0075): a operação pelo domínio do dado
/// de membro e o resultado pelo estado do grupo e das ocorrências.
/// </summary>
public sealed class AgregadoDeGrupoTests
{
    [Theory]
    [InlineData(TipoDoDado.SimOuNao, OperacaoAgregado.Existe)]
    [InlineData(TipoDoDado.Opcao, OperacaoAgregado.ValoresPresentes)]
    public void OperacaoDoDominio_SaiDoTipoDoDadoDoDadoDeMembro(TipoDoDado tipo, OperacaoAgregado esperada) =>
        AgregadoDeGrupo.OperacaoDoDominio(tipo).Should().Be(esperada);

    [Fact]
    public void OperacaoDoDominio_DominioQueNaoSeResume_NaoTemOperacao() =>
        AgregadoDeGrupo.OperacaoDoDominio(TipoDoDado.Numerico).Should().BeNull();

    [Fact]
    public void OperacaoDoDominio_SemTipoDoDado_NaoTemOperacao() =>
        AgregadoDeGrupo.OperacaoDoDominio(null).Should().BeNull();

    [Theory]
    [InlineData(new[] { false, true }, true)]
    [InlineData(new[] { false, false }, false)]
    public void Calcular_Existe_VerdadeiroQuandoAlgumaOcorrenciaRespondeuVerdadeiro(bool[] respostas, bool esperado)
    {
        AvaliacaoGrupo grupo = Grupo(EstadoDado.Resolvido, [.. respostas.Select(static r => Resolvido(r))]);

        DadoResolvido agregado = AgregadoDeGrupo.Calcular(grupo, "MENOR_SOB_GUARDA", OperacaoAgregado.Existe);

        agregado.Valor!.Value.GetBoolean().Should().Be(esperado);
    }

    [Fact]
    public void Calcular_ValoresPresentes_UneOsValoresDasOcorrencias()
    {
        AvaliacaoGrupo grupo = Grupo(EstadoDado.Resolvido, [Resolvido("RURAL"), Resolvido("URBANA"), Resolvido("RURAL")]);

        DadoResolvido agregado = AgregadoDeGrupo.Calcular(grupo, "MENOR_SOB_GUARDA", OperacaoAgregado.ValoresPresentes);

        agregado.Valor!.Value.EnumerateArray().Select(static v => v.GetString()).Should().Equal("RURAL", "URBANA");
    }

    [Theory]
    [InlineData(EstadoDado.NaoAplicavel)]
    [InlineData(EstadoDado.NaoInformado)]
    public void Calcular_GrupoOcultoOuNaoInformado_ResolveVazio(EstadoDado estado)
    {
        AvaliacaoGrupo grupo = Grupo(estado, [Resolvido(true)]);

        AgregadoDeGrupo.Calcular(grupo, "MENOR_SOB_GUARDA", OperacaoAgregado.Existe).Valor!.Value.GetBoolean().Should().BeFalse();
        AgregadoDeGrupo.Calcular(grupo, "MENOR_SOB_GUARDA", OperacaoAgregado.ValoresPresentes).Valor!.Value.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void Calcular_GrupoPendente_DeixaOAgregadoPendente()
    {
        AgregadoDeGrupo.Calcular(Grupo(EstadoDado.Indeterminado, []), "MENOR_SOB_GUARDA", OperacaoAgregado.Existe).Estado
            .Should().Be(EstadoDado.Indeterminado);
    }

    private static DadoResolvido Resolvido(object valor) => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(valor));

    private static AvaliacaoGrupo Grupo(EstadoDado estado, IReadOnlyList<DadoResolvido> dadosDasOcorrencias) => new(
        "COMPOSICAO", "DADOS", Ternario.Verdadeiro, Ternario.Falso, estado, ContagemValida: true, OcorrenciaDoCandidatoValida: true,
        [.. dadosDasOcorrencias.Select(static (f, i) => new AvaliacaoOcorrencia(
            $"m{i}", [], new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["MENOR_SOB_GUARDA"] = f }, EstadoDado.Resolvido))]);
}
