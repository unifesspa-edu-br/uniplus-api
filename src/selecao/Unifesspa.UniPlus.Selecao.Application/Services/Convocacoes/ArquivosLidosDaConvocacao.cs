namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Os arquivos das convocações da inscrição, lidos com a permissão do formulário pedido, o preenchimento que responde por
/// eles e o instante dessa leitura, com o fuso do dia.
/// </summary>
internal sealed record ArquivosLidosDaConvocacao(
    ArquivosDaInscricao Arquivos, PreenchimentoDaConvocacaoQueRecebeArquivo Preenchimento, EnvioDasRespostas Envio);
