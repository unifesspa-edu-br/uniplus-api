namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

public sealed class ConhecimentoDosDadosDaCopiaTests
{
    [Fact]
    public void CalculadosSemRespostaNemRegraDoProcesso_ExcluiDeclaradosDependentesEExigemCalculo()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(processo.Declaracao(), Catalogo());
        conhecimento.Catalogo.CalculadosSemRespostaNemRegraDoProcesso(ConhecimentoDosDados.MapaDeDerivacoes([], conhecimento.Catalogo.DependenciasDosDerivados))
            .Should().Equal("MODALIDADE_CONVOCACAO");
    }

    private static CatalogoDosDadosCitados Catalogo() => new(new Dictionary<string, string>(), ["DECLARADO"],
        new Dictionary<string, IReadOnlyCollection<string>> { ["REGIME_DE_VAGA"] = ["ANTIGO"] })
    {
        DadosCalculados = ["MODALIDADE_CONVOCACAO", "REGIME_DE_VAGA", "FAIXA_DE_RENDA"],
        DadosQueExigemCalculo = ["FAIXA_DE_RENDA"],
    };
}
