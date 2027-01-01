namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um pedido de geração do documento do resultado de um item do edital. Nenhuma inscrição é identificada.</summary>
/// <param name="Id">O identificador do documento.</param>
/// <param name="CalculoId">O cálculo da classificação de que o documento é gerado; nulo no documento que sai de outra origem.</param>
/// <param name="Situacao">Em que pé está a geração.</param>
/// <param name="Falha">Por que a geração falhou; nula fora de <c>FALHOU</c>.</param>
/// <param name="PedidoEm">Quando a geração foi pedida.</param>
/// <param name="GeradoEm">Quando os arquivos ficaram prontos.</param>
/// <param name="ContaPodeAbrirArquivos">Se quem consulta tem hoje o que abrir os arquivos exige.</param>
/// <param name="Arquivos">Os arquivos gerados, na ordem de publicação; vazia fora de <c>PRONTO</c>.</param>
/// <param name="Assinantes">Quem assina o documento, na ordem da lista da fase.</param>
public sealed record DocumentoDoResultadoDto(
    Guid Id,
    Guid? CalculoId,
    [property: Description("Em que pé está a geração. PRONTO não diz que o documento ainda corresponde aos dados atuais.")]
    CodigoComRotulo<SituacaoDoDocumentoDoResultado> Situacao,
    [property: Description("Por que a geração falhou. Só vem em FALHOU, e nunca traz conteúdo do documento.")]
    CodigoComRotulo<FalhaNaGeracaoDoDocumento>? Falha,
    DateTimeOffset PedidoEm,
    DateTimeOffset? GeradoEm,
    [property: Description("Se a conta pode abrir os arquivos: exige publicar os documentos da fase e consultar os dados identificadores e os sensíveis na unidade da fase.")]
    bool ContaPodeAbrirArquivos,
    [property: Description("Os arquivos, na ordem de publicação. Só vem preenchida em PRONTO.")]
    IReadOnlyList<ArquivoDoDocumentoDoResultadoDto> Arquivos,
    [property: Description("Quem assina o documento, na ordem da lista de assinantes da fase, como estava no momento do pedido. Quem não podia assinar não aparece.")]
    IReadOnlyList<AssinanteDoDocumentoDoResultadoDto> Assinantes);

/// <summary>Uma pessoa que assina o documento do resultado.</summary>
/// <param name="Posicao">A posição na lista de assinantes da fase, a partir de 1; falta o número de quem não podia assinar.</param>
/// <param name="Nome">O nome no momento do pedido.</param>
public sealed record AssinanteDoDocumentoDoResultadoDto(int Posicao, string Nome)
{
    public override string ToString() => nameof(AssinanteDoDocumentoDoResultadoDto);
}

/// <summary>Um arquivo do documento do resultado. O endereço para abri-lo é pedido à parte.</summary>
/// <param name="Id">O identificador do arquivo.</param>
/// <param name="Nome">O nome do arquivo.</param>
/// <param name="Anexo">O anexo do resultado a que o arquivo pertence.</param>
/// <param name="Formato">O formato do arquivo. Só o PDF recebe assinatura.</param>
/// <param name="Parte">A posição do arquivo no anexo e no formato, a partir de 1.</param>
/// <param name="TotalDePartes">Em quantos arquivos o anexo saiu nesse formato.</param>
/// <param name="TamanhoEmBytes">O tamanho do arquivo.</param>
/// <param name="Assinado">O envio mais recente do PDF assinado ou, após a publicação, o usado no ato.</param>
/// <param name="AssinadoConfirmado">O envio confirmado mais recente do PDF ou, após a publicação, o usado no ato.</param>
/// <param name="Colunas">As colunas do arquivo gerado, na ordem.</param>
public sealed record ArquivoDoDocumentoDoResultadoDto(
    Guid Id, string Nome, CodigoComRotulo<AnexoDoResultado> Anexo, CodigoComRotulo<FormatoDeDocumento> Formato, int Parte, int TotalDePartes,
    long TamanhoEmBytes, AssinadoDoResultadoDto? Assinado, AssinadoConfirmadoDoResultadoDto? AssinadoConfirmado,
    [property: Description("As colunas do arquivo gerado, na ordem. Nulo quando o documento precisa ser gerado de novo porque o modelo mudou. O PDF assinado enviado segue o arquivo gerado de origem.")]
    IReadOnlyList<ColunaDoDocumentoDoResultadoDto>? Colunas);

/// <summary>Uma coluna do arquivo gerado do resultado.</summary>
public sealed record ColunaDoDocumentoDoResultadoDto(string Cabecalho, bool IdentificaPessoa);

/// <summary>O envio confirmado do PDF assinado.</summary>
public sealed record AssinadoConfirmadoDoResultadoDto(Guid Id, DateTimeOffset ConfirmadoEm);
