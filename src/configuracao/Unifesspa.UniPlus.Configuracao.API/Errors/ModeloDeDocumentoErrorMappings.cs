namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

internal static class ModeloDeDocumentoErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado, new(404, "uniplus.configuracao.modelo_documento.arquivo_nao_encontrado", "Arquivo do modelo não encontrado")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.ObjetoNaoEncontrado, new(422, "uniplus.configuracao.modelo_documento.objeto_nao_encontrado", "Arquivo ainda não enviado")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado, new(404, "uniplus.configuracao.modelo_documento.nao_encontrado", "Modelo de documento não encontrado")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio, new(422, "uniplus.configuracao.modelo_documento.nome_obrigatorio", "Nome do modelo obrigatório")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho, new(422, "uniplus.configuracao.modelo_documento.nome_tamanho", "Nome do modelo muito longo")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho, new(422, "uniplus.configuracao.modelo_documento.descricao_tamanho", "Descrição do modelo muito longa")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente, new(422, "uniplus.configuracao.modelo_documento.tipo_documento_inexistente", "Tipo de documento inexistente")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio, new(422, "uniplus.configuracao.modelo_documento.tipo_documento_obrigatorio", "Tipo de documento obrigatório")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.FormatoNaoAceito, new(422, "uniplus.configuracao.modelo_documento.formato_nao_aceito", "Formato de arquivo não aceito")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.NomeArquivoInvalido, new(422, "uniplus.configuracao.modelo_documento.nome_arquivo_invalido", "Nome de arquivo inválido")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo, new(409, "uniplus.configuracao.modelo_documento.formato_ja_existe_no_modelo", "O modelo já tem arquivo neste formato")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado, new(422, "uniplus.configuracao.modelo_documento.sem_arquivo_confirmado", "Modelo sem arquivo confirmado")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo, new(422, "uniplus.configuracao.modelo_documento.ultimo_arquivo_de_modelo_ativo", "Último arquivo de modelo ativo")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda, new(422, "uniplus.configuracao.modelo_documento.tipo_de_modelo_ativo_nao_muda", "Tipo de modelo ativo não pode mudar")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.TamanhoExcedido, new(422, "uniplus.configuracao.modelo_documento.tamanho_excedido", "Arquivo acima do tamanho máximo")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.ConteudoDivergeDoFormato, new(422, "uniplus.configuracao.modelo_documento.conteudo_diverge_do_formato", "Conteúdo diferente do formato")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.ContemMacro, new(422, "uniplus.configuracao.modelo_documento.contem_macro", "Arquivo com macro")),
        new(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao, new(422, "uniplus.configuracao.modelo_documento.status_invalido_para_confirmacao", "Envio não pode ser confirmado")),
    ];
}
