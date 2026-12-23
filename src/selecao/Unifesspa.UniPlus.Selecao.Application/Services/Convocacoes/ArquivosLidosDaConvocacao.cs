namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

/// <summary>
/// Os arquivos das convocações da inscrição, lidos com a permissão do formulário pedido, o preenchimento que responde por
/// eles e o instante dessa leitura.
/// </summary>
internal sealed record ArquivosLidosDaConvocacao(
    ArquivosDaInscricao Arquivos, PreenchimentoDaConvocacaoQueRecebeArquivo Preenchimento, DateTimeOffset Instante);
