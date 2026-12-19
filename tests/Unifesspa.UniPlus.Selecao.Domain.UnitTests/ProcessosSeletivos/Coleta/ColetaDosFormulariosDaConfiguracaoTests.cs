namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste;

/// <summary>A coleta de todos os formulários da configuração, no ponto de uso que a publicação e as conferências compartilham.</summary>
public sealed class ColetaDosFormulariosDaConfiguracaoTests
{
    private readonly ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste _cenario = Criar();

    private IReadOnlyList<ColetaDoFormulario> Coletas => ColetaDoFormulario.DosFormularios(_cenario.Processo.Declaracao());

    private ColetaDoFormulario Coleta(string codigo) => Coletas.Single(coleta => coleta.Formulario.Codigo.Valor == codigo);

    [Fact(DisplayName = "A configuração com os formulários em ordem não canônica traz as coletas pela ordem ordinal do código")]
    public void OrdemNaoCanonica_TrazAsColetasPelaOrdemOrdinalDoCodigo() =>
        Coletas.Select(static coleta => coleta.Formulario.Codigo.Valor).Should().Equal("HABILITACAO", "INSCRICAO", "ISENCAO_TAXA", "RECURSO_RESULTADO");

    [Fact(DisplayName = "Cada coleta traz só os campos do próprio formulário")]
    public void CadaColeta_TrazSoOsCamposDoProprioFormulario()
    {
        Coleta("HABILITACAO").Produz(DadoDaHabilitacao).Should().BeTrue();
        Coleta("HABILITACAO").Produz(DadoDaInscricao).Should().BeFalse();
        Coleta("ISENCAO_TAXA").Produz(DadoDaIsencao).Should().BeTrue();
        Coleta("ISENCAO_TAXA").Produz(DadoDaHabilitacao).Should().BeFalse();
        Coleta("INSCRICAO").Produz(DadoDaInscricao).Should().BeTrue();
        Coleta("INSCRICAO").Produz(DadoDaIsencao).Should().BeFalse();
    }
}
