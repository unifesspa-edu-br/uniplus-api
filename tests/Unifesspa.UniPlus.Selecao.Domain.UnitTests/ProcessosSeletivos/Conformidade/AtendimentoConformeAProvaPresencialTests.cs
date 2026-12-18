namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Conformidade;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtendimentoConformeAProvaPresencialTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    public void Avaliar_ProvaEAtendimento_IndicaSeAtendimentoEstaRegular(bool prova, bool item, bool esperado)
    {
        ProcessoSeletivo processo = new CidadeDeProvaBuilder().Construir();
        processo.DefinirProvaPresencial(prova, prova ? [new("1504208", "PA")] : [], 100).IsSuccess.Should().BeTrue();
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar([], item ? [RecursoOfertado.Criar(Guid.NewGuid(), "LEDOR", "Ledor")] : [], []).Value!;
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
        Itens(processo).Single(i => i.Codigo == "atendimento_especializado_ausente").Ok.Should().Be(esperado);
    }

    [Fact]
    public void Avaliar_ProvaNaoDeclaradaESemAtendimento_ApontaSomenteFaltaDaProva()
    {
        ProcessoSeletivo processo = new CidadeDeProvaBuilder().Construir();
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        IReadOnlyList<ItemConformidade> itens = Itens(processo);
        itens.Single(i => i.Codigo == "atendimento_especializado_ausente").Ok.Should().BeTrue();
        itens.Single(i => i.Codigo == "prova_presencial").Ok.Should().BeFalse();
    }

    private static IReadOnlyList<ItemConformidade> Itens(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo));
}
