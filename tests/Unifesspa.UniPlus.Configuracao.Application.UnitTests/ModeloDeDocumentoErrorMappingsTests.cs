namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.API.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ModeloDeDocumentoErrorMappingsTests
{
    [Theory]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado, 404, "uniplus.configuracao.modelo_documento.arquivo_nao_encontrado", "Arquivo do modelo não encontrado")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ObjetoNaoEncontrado, 422, "uniplus.configuracao.modelo_documento.objeto_nao_encontrado", "Arquivo ainda não enviado")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado, 404, "uniplus.configuracao.modelo_documento.nao_encontrado", "Modelo de documento não encontrado")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio, 422, "uniplus.configuracao.modelo_documento.nome_obrigatorio", "Nome do modelo obrigatório")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho, 422, "uniplus.configuracao.modelo_documento.nome_tamanho", "Nome do modelo muito longo")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho, 422, "uniplus.configuracao.modelo_documento.descricao_tamanho", "Descrição do modelo muito longa")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente, 422, "uniplus.configuracao.modelo_documento.tipo_documento_inexistente", "Tipo de documento inexistente")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio, 422, "uniplus.configuracao.modelo_documento.tipo_documento_obrigatorio", "Tipo de documento obrigatório")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.FormatoNaoAceito, 422, "uniplus.configuracao.modelo_documento.formato_nao_aceito", "Formato de arquivo não aceito")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeArquivoInvalido, 422, "uniplus.configuracao.modelo_documento.nome_arquivo_invalido", "Nome de arquivo inválido")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo, 409, "uniplus.configuracao.modelo_documento.formato_ja_existe_no_modelo", "O modelo já tem arquivo neste formato")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado, 422, "uniplus.configuracao.modelo_documento.sem_arquivo_confirmado", "Modelo sem arquivo confirmado")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo, 422, "uniplus.configuracao.modelo_documento.ultimo_arquivo_de_modelo_ativo", "Último arquivo de modelo ativo")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda, 422, "uniplus.configuracao.modelo_documento.tipo_de_modelo_ativo_nao_muda", "Tipo de modelo ativo não pode mudar")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TamanhoExcedido, 422, "uniplus.configuracao.modelo_documento.tamanho_excedido", "Arquivo acima do tamanho máximo")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ConteudoDivergeDoFormato, 422, "uniplus.configuracao.modelo_documento.conteudo_diverge_do_formato", "Conteúdo diferente do formato")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ContemMacro, 422, "uniplus.configuracao.modelo_documento.contem_macro", "Arquivo com macro")]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao, 422, "uniplus.configuracao.modelo_documento.status_invalido_para_confirmacao", "Envio não pode ser confirmado")]
    public void Mapeamento_CodigoConhecido_ExpõeContratoEDescricao(string codigo, int status, string publico, string titulo)
    {
        DomainErrorMapping mapeamento = ModeloDeDocumentoErrorMappings.Todos.Single(item => item.Key == codigo).Value;
        mapeamento.Status.Should().Be(status);
        mapeamento.Code.Should().Be(publico);
        mapeamento.Title.Should().Be(titulo);
        using JsonDocument documento = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "contracts", "descricoes-de-erros.json")));
        documento.RootElement.GetProperty("descricoes").EnumerateArray()
            .Count(item => item.GetProperty("codigo").GetString() == publico).Should().Be(1);
    }

    [Theory]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ObjetoNaoEncontrado)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.FormatoNaoAceito)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.NomeArquivoInvalido)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.TamanhoExcedido)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ConteudoDivergeDoFormato)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.ContemMacro)]
    [InlineData(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao)]
    public void Descricao_CodigoDoCadastro_NaoUsaOrientacaoGenerica(string codigo)
    {
        string publico = ModeloDeDocumentoErrorMappings.Todos.Single(item => item.Key == codigo).Value.Code;
        using JsonDocument documento = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "contracts", "descricoes-de-erros.json")));
        JsonElement descricao = documento.RootElement.GetProperty("descricoes").EnumerateArray()
            .Single(item => item.GetProperty("codigo").GetString() == publico);
        descricao.GetProperty("comoResolver").EnumerateArray().Select(item => item.GetString())
            .Should().NotContain("Confira os dados e tente novamente.");
    }
}
