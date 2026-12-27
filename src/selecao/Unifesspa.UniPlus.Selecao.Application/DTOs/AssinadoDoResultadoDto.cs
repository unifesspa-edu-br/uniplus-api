namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que o envio do PDF assinado precisa para mandar o arquivo ao armazenamento.</summary>
/// <param name="Id">O identificador do envio.</param>
/// <param name="UrlUpload">Para onde o arquivo é enviado, por PUT, em poucos minutos.</param>
/// <param name="ContentTypeExigido">O valor exato do cabeçalho <c>Content-Type</c> do PUT.</param>
/// <param name="ExpiraEm">Até quando o endereço vale.</param>
public sealed record IniciarEnvioDoAssinadoDto(Guid Id, Uri UrlUpload, string ContentTypeExigido, DateTimeOffset ExpiraEm);

/// <summary>Um envio do PDF do resultado com as assinaturas.</summary>
/// <param name="Id">O identificador do envio.</param>
/// <param name="Situacao">Em que pé está o envio.</param>
/// <param name="MotivoDaRecusa">Por que a verificação recusou o arquivo; nulo fora de <c>RECUSADO</c>.</param>
/// <param name="Mensagem">O que dizer a quem enviou; nula no confirmado e no pendente.</param>
/// <param name="CriadoEm">Quando o envio foi iniciado.</param>
/// <param name="ConfirmadoEm">Quando o arquivo passou pela verificação.</param>
public sealed record AssinadoDoResultadoDto(
    Guid Id, CodigoComRotulo<StatusArquivoEnviado> Situacao, string? MotivoDaRecusa, string? Mensagem, DateTimeOffset CriadoEm,
    DateTimeOffset? ConfirmadoEm);
