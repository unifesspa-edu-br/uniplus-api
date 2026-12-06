namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal static class RecusasDoModeloDeDocumento
{
    public static DomainError ArquivoNaoEncontrado => new(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado, "O arquivo informado não existe neste modelo ou ainda não foi confirmado.");
    public static DomainError NaoEncontrado => new(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado, "O modelo de documento informado não existe.");
    public static DomainError TipoInexistente => new(ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoInexistente, "O tipo de documento escolhido não está cadastrado. Escolha um tipo da lista.");
}
