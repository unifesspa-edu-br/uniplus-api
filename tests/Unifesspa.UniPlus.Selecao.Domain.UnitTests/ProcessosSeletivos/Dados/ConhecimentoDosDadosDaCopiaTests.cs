namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class ConhecimentoDosDadosDaCopiaTests
{
    [Fact]
    public void ComACopia_SubstituiColetaESomaDependenciasSemAlterarOriginal()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        ConhecimentoDosDados original = ConhecimentoDosDados.Da(processo.Declaracao(), Catalogo());
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        CopiaDeModeloDeFormulario copia = new(formulario.Codigo, new("Cópia", FormularioDeTeste.Paginas(), [Item("NOVO", 0)], [], []), [],
            new ModeloDeOrigem(Guid.CreateVersion7(), "MODELO", "Modelo"));
        ConhecimentoDosDados alterado = original.ComACopia(ColetaDoFormulario.DaCopia(formulario, copia), [DerivadoQueDependeDe("NOVO")]);
        alterado.Coletas.Should().HaveCount(original.Coletas.Count);
        alterado.Coletas.Single(c => c.Formulario.Codigo == formulario.Codigo).DadosDosItens.Should().Equal("NOVO");
        alterado.Catalogo.DependenciasDosDerivados["REGIME_DE_VAGA"].Should().BeEquivalentTo("ANTIGO", "NOVO");
        original.Catalogo.DependenciasDosDerivados["REGIME_DE_VAGA"].Should().Equal("ANTIGO");
    }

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
