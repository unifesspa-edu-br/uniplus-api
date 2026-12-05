namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicarModeloFormularioDadoSemCalculoTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    [Fact]
    public async Task Aplicar_RendaPorPessoaSemCalculo_RecusaComNomeDoCatalogo()
    {
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "RENDA_PER_CAPITA", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));

        FieldError recusa = resultado.Errors.Single(e => e.Error.Code == AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
        recusa.Origem.Should().Be("RENDA_PER_CAPITA");
        recusa.Error.Message.Should().Be("O modelo cita o dado 'Renda por pessoa da família' (dado calculado), que o processo não calcula: o sistema não tem cálculo para ele. Retire a citação ou use outro dado.");
    }

    [Fact]
    public async Task Aplicar_FaixaEtariaComDataDeNascimento_Aceita()
    {
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 1), "FAIXA_ETARIA", "IGUAL", 18);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, Modelo(PapelDoFormularioDeTeste.Habilitacao, [Item("DATA_NASCIMENTO", 0, "DATA"), item]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }
}
