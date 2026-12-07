namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.ModelosDeDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public sealed class ProjecaoDaVerificacaoDoArquivoTests
{
    [Fact]
    public void Arquivo_EmVerificacao_ExibeSituacaoEMensagem()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        modelo.EnviarParaVerificacao(arquivo, "etag");
        ArquivoDoModeloDto dto = ModeloDeDocumentoMapping.Arquivo(arquivo);
        dto.Situacao.Codigo.Should().Be("EM_VERIFICACAO");
        dto.Mensagem.Should().Be("Arquivo em verificação. Isso costuma levar poucos segundos.");
        dto.MotivoDaRecusa.Should().BeNull();
    }

    [Fact]
    public void Arquivo_Recusado_ExibeCodigoEMensagem()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, MotivoDeRecusaDoArquivo.PdfComSenha);
        ArquivoDoModeloDto dto = ModeloDeDocumentoMapping.Arquivo(arquivo);
        dto.Situacao.Codigo.Should().Be("RECUSADO");
        dto.MotivoDaRecusa.Should().Be("PDF_COM_SENHA");
        dto.Mensagem.Should().Be("Este PDF está protegido por senha. Envie o arquivo sem senha.");
    }

    private static (ModeloDeDocumento, ArquivoDoModeloDeDocumento) CriarArquivo()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        return (modelo, modelo.IniciarEnvio("PDF", "modelo", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.FromMinutes(5)).Value!);
    }
}
