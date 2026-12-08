namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RequisitosDoDocumentoTests
{
    [Theory]
    [InlineData(LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1)]
    [InlineData((long)int.MaxValue + 1)]
    public void Declarar_TamanhoHerdadoAcimaDoTeto_RecusaSemRequisitos(long tamanho)
    {
        FormatosPermitidos formatos = FormatosPermitidos.Criar(false, [("PDF", null)]).Value!;
        PadraoDeArquivoDoTipo padrao = new(["PDF"], tamanho);

        Result<RequisitosDoDocumento> resultado = RequisitosDoDocumento.Declarar(new ArquivoDeclaradoNaExigencia(formatos, null), padrao, null, null);

        resultado.IsFailure.Should().BeTrue();
        resultado.Value.Should().BeNull();
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(FormatosDoDocumentoErrorCodes.TamanhoMaximoBytesInvalido);
    }

    [Fact]
    public void Declarar_TamanhoHerdadoNoTeto_AceitaOTamanhoDoTipo()
    {
        FormatosPermitidos formatos = FormatosPermitidos.Criar(false, [("PDF", null)]).Value!;
        PadraoDeArquivoDoTipo padrao = new(["PDF"], LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes);

        Result<RequisitosDoDocumento> resultado = RequisitosDoDocumento.Declarar(new ArquivoDeclaradoNaExigencia(formatos, null), padrao, null, null);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBeNull();
        resultado.Value!.TamanhoMaximoBytes.Should().Be((int)LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes);
        resultado.Value.TamanhoHerdado.Should().BeTrue();
    }
}
