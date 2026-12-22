namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

/// <summary>Só o julgamento da classificação grava o resultado em claro.</summary>
public sealed class ProtecaoDoResultadoTests
{
    [Fact]
    public void ResultadoExigeCifra_EntreTodosOsTiposDeDecisao_SoAClassificacaoDispensa()
    {
        TipoMotivoDeDecisao[] tipos = Enum.GetValues<TipoMotivoDeDecisao>();

        tipos.Should().HaveCount(8);
        tipos.Where(tipo => !JulgamentoDe(tipo).ResultadoExigeCifra).Should().Equal(TipoMotivoDeDecisao.Classificacao);
    }

    [Fact]
    public void ExigeCifra_TipoDesconhecido_Exige() => ProtecaoDoResultado.ExigeCifra((TipoMotivoDeDecisao)99).Should().BeTrue();

    private static JulgamentoDeRecurso JulgamentoDe(TipoMotivoDeDecisao tipo) => JulgamentoDeRecurso.Abrir(
        Guid.CreateVersion7(), Guid.CreateVersion7(),
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, null, null), BancaDeTeste.Dia(0));
}
