namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public sealed class DadosCalculadosDoCatalogoTests
{
    [Fact]
    public void ConhecidoNaInscricao_DependeDeDadoConhecidoDepois_Recusa()
    {
        DadosCalculadosDoCatalogo catalogo = DadosCalculadosDoCatalogo.De([
            new DadoCalculadoDoCatalogo("PRIMEIRO", "Primeiro", "INSCRICAO", ["SEGUNDO"]),
            new DadoCalculadoDoCatalogo("SEGUNDO", "Segundo", "INSCRICAO", ["TERCEIRO"]),
            new DadoCalculadoDoCatalogo("TERCEIRO", "Terceiro", "RESULTADO_FINAL", []),
        ]);

        catalogo.ConhecidoNaInscricao("PRIMEIRO").Should().BeFalse();
        catalogo.ConhecidoNaInscricao("CAMPO_COLETADO").Should().BeTrue();
    }
}
