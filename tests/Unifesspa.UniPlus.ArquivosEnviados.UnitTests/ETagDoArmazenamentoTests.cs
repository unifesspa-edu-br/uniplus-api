namespace Unifesspa.UniPlus.ArquivosEnviados.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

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
        FieldError recusa = ETagDoArmazenamento.Recusa(etag);
        recusa.Field.Should().Be("etag");
        recusa.Error.Code.Should().Be(codigo);
        TextoSemTermosTecnicosDeTeste.Conferir(recusa.Error.Message, "Não foi possível confirmar o envio do arquivo. Envie o arquivo de novo.");
    }

    [Fact]
    public void Normalizar_ETagNoLimiteOuAcima_RespeitaLimite()
    {
        ETagDoArmazenamento.Normalizar(new string('a', 200)).Should().HaveLength(200);
        ETagDoArmazenamento.Normalizar(new string('a', 201)).Should().BeNull();
        ETagDoArmazenamento.Recusa(new string('a', 201)).Error.Code.Should().Be(CodigosDeValidacao.Formato);
    }
}
