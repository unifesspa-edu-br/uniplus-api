namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O rótulo omitido de um item de avaliação ou de um nível da escala de atendimento é recusado pelo domínio, no campo do
/// item ou do nível, junto das demais recusas da etapa.
/// </summary>
public sealed class EscritaDasEtapasDoProcessoRotulosTests
{
    private static EtapaProcessoInput Etapa(
        IReadOnlyList<ItemDeAvaliacaoInput>? itens = null, IReadOnlyList<NivelDeAtendimentoInput>? niveis = null) => new(
        "Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), Guid.CreateVersion7(), 1, 1m, null,
        Produtos: [], Bancas: [], Recursos: [], ItensDeAvaliacao: itens, EscalaDeAtendimento: niveis,
        CondicaoDoPublico: TestSupport.CenariosDeDefinirEtapas.PublicoAmplaConcorrencia());

    private static (string?, string)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    [Theory(DisplayName = "O rótulo do item de avaliação ausente, nulo, vazio ou em branco é recusado no campo do item")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Conferir_RotuloDoItemAusente_RecusaOCampo(string? rotulo)
    {
        Result resultado = EscritaDasEtapasDoProcesso.Conferir([Etapa(itens: [new ItemDeAvaliacaoInput(rotulo, 10m, null)])]);

        Recusas(resultado).Should().Equal(("etapas[0].itensDeAvaliacao[0].rotulo", "ItemDeAvaliacao.RotuloInvalido"));
    }

    [Fact(DisplayName = "O rótulo do item ausente vem junto da pontuação máxima zero do mesmo item")]
    public void Conferir_RotuloAusenteEPontuacaoZero_RecusaAsDuas()
    {
        Result resultado = EscritaDasEtapasDoProcesso.Conferir([Etapa(itens: [new ItemDeAvaliacaoInput(null, 0m, null)])]);

        Recusas(resultado).Should().Equal(
            ("etapas[0].itensDeAvaliacao[0].rotulo", "ItemDeAvaliacao.RotuloInvalido"),
            ("etapas[0].itensDeAvaliacao[0].pontuacaoMaxima", "ItemDeAvaliacao.PontuacaoMaximaInvalida"));
    }

    [Fact(DisplayName = "O rótulo ausente de um item vem junto do rótulo ausente de outro item")]
    public void Conferir_RotuloAusenteEmDoisItens_RecusaOsDois()
    {
        Result resultado = EscritaDasEtapasDoProcesso.Conferir(
            [Etapa(itens: [new ItemDeAvaliacaoInput(null, 10m, null), new ItemDeAvaliacaoInput("Coerência", 10m, null), new ItemDeAvaliacaoInput(null, 10m, null)])]);

        Recusas(resultado).Select(static r => r.Item1).Should().Equal(
            "etapas[0].itensDeAvaliacao[0].rotulo", "etapas[0].itensDeAvaliacao[2].rotulo");
    }

    [Fact(DisplayName = "O item de avaliação com rótulo informado e válido é aceito")]
    public void Conferir_RotuloDoItemValido_Aceita() =>
        EscritaDasEtapasDoProcesso.Conferir([Etapa(itens: [new ItemDeAvaliacaoInput("Coerência", 10m, null)])]).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "O rótulo do nível de atendimento ausente, nulo, vazio ou em branco é recusado no campo do nível")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Conferir_RotuloDoNivelAusente_RecusaOCampo(string? rotulo)
    {
        Result resultado = EscritaDasEtapasDoProcesso.Conferir([Etapa(niveis: [new NivelDeAtendimentoInput(rotulo, 1m)])]);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("etapas[0].escalaDeAtendimento[0].rotulo");
    }

    [Fact(DisplayName = "O rótulo do nível ausente vem junto da fração ausente do mesmo nível e da falta do nível completo")]
    public void Conferir_RotuloAusenteEFracaoAusente_RecusaAsDuas()
    {
        Result resultado = EscritaDasEtapasDoProcesso.Conferir([Etapa(niveis: [new NivelDeAtendimentoInput(null, null)])]);

        resultado.Errors.Select(static e => e.Field).Should().Equal(
            "etapas[0].escalaDeAtendimento[0].rotulo", "etapas[0].escalaDeAtendimento[0].fracao", "etapas[0].escalaDeAtendimento");
    }

    [Fact(DisplayName = "O nível de atendimento com rótulo informado e válido é aceito")]
    public void Conferir_RotuloDoNivelValido_Aceita() =>
        EscritaDasEtapasDoProcesso.Conferir([Etapa(niveis: [new NivelDeAtendimentoInput("Atende", 1m)])]).IsSuccess.Should().BeTrue();
}
