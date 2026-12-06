namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDosTermosDaConvocacao;

public sealed class AplicacaoDoModeloComTermoDaConvocacaoTests
{
    [Fact]
    public async Task Aplicar_HabilitacaoDepoisDoResultado_CopiaTermoDaConvocacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, ModeloComTermo(cenario, PapelDoFormularioDeTeste.Habilitacao));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        cenario.Processo.TermosExigidos.Single().Exibicao!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("MODALIDADE_CONVOCACAO");
    }

    [Fact]
    public async Task Aplicar_InscricaoAntesDoResultado_RecusaTermoDaConvocacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao));
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        cenario.Processo.TermosExigidos.Should().BeEmpty();
    }

}
