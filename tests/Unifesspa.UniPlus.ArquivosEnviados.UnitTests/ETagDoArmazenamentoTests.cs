namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class ETagDoArmazenamentoTests
{
    [Theory]
    [InlineData(null, CodigosDeValidacao.Obrigatorio)]
    [InlineData("", CodigosDeValidacao.Obrigatorio)]
    [InlineData("  ", CodigosDeValidacao.Obrigatorio)]
    [InlineData("a\0b", CodigosDeValidacao.Formato)]
    public void Recusa_ETagInvalido_InformaCampoECodigo(string? etag, string codigo)
    {
        ETagDoArmazenamento.Normalizar(etag).Should().BeNull();
        ETagDoArmazenamento.Recusa(etag).Should().Be(new FieldError("etag", new(codigo, "Informe um ETag válido com até 200 caracteres.")));
    }

    [Fact]
    public void Normalizar_ETagNoLimiteOuAcima_RespeitaLimite()
    {
        ETagDoArmazenamento.Normalizar(new string('a', 200)).Should().HaveLength(200);
        ETagDoArmazenamento.Normalizar(new string('a', 201)).Should().BeNull();
        ETagDoArmazenamento.Recusa(new string('a', 201)).Error.Code.Should().Be(CodigosDeValidacao.Formato);
    }
}
