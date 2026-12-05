namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloOrdemDaModalidadeTests
{
    [Fact]
    public async Task Aplicar_CondicaoAntesDaDependenciaDaModalidade_Recusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, Quando("CERTIFICADO", true)));
        DadoColetadoInput item = ItemQueCita(Item("QUILOMBOLA", 0), "MODALIDADE", "ALGUM_DE", new[] { "AC" });

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(
            Modelo(PapelDoFormularioDeTeste.Inscricao, [item, Item("CERTIFICADO", 1)]));

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(e => e.Error.Code == "GrafoFormulario.CitaDadoPosterior");
    }
}
