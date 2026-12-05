namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ModalidadeNaAplicacaoDoModeloDeTeste;

public sealed class AplicacaoDoModeloComModalidadesNaoOfertadasTests
{
    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    public async Task Aplicar_ModalidadeNaoOfertada_NomeiaModalidade(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        CadastrarModalidades(cenario);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloNaPosicao(cenario, posicao, ["AC", "AC_PCD"]));
        Detalhe(resultado).Should().Be("O valor 'AC_PCD — Ampla concorrência, pessoa com deficiência' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    public async Task Aplicar_DuasModalidadesNaoOfertadas_ListaAmbasNaMesmaRecusa(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        CadastrarModalidades(cenario);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloNaPosicao(cenario, posicao, ["AC", "AC_PCD", "LB_PCD"]));
        Detalhe(resultado).Should().Contain("'AC_PCD — Ampla concorrência, pessoa com deficiência', 'LB_PCD — Reserva para pessoa com deficiência'");
    }

    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("termo")]
    public async Task Aplicar_ModalidadeSemCadastroVivo_CitaSomenteCodigo(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloNaPosicao(cenario, posicao, ["AC_PCD"]));
        Detalhe(resultado).Should().Be("O valor 'AC_PCD' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    private static string Detalhe(Result<AplicacaoDeModeloDto> resultado)
    {
        resultado.IsFailure.Should().BeTrue();
        FieldError erro = resultado.Errors.Should().ContainSingle().Which;
        erro.Error.Code.Should().Be(PredicadoDnfErrorCodes.ValorForaDoDominio);
        return erro.Error.Message;
    }
}
