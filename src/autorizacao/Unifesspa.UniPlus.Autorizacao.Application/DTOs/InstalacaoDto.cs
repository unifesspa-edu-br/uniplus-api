namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Instalação como a API a expõe a quem a iniciou. Nunca traz o código nem o resumo dele.</summary>
/// <param name="Situacao">Em que ponto a instalação está, do envio do documento à confirmação.</param>
/// <param name="CodigoExpiraEm">Fim do prazo do código; nulo fora da espera do código (antes do envio e em estado terminal).</param>
/// <param name="TentativasRestantes">Códigos errados que ainda se admitem; nulo fora da espera do código (antes do envio e em estado terminal).</param>
public sealed record InstalacaoDto(
    Guid Id,
    CodigoComRotulo<SituacaoDaInstalacao> Situacao,
    string NumeroDoDocumento,
    IReadOnlyList<IdentidadeDto> Gestores,
    DateTimeOffset IniciadaEm,
    DateTimeOffset? CodigoExpiraEm,
    int? TentativasRestantes);

/// <summary>Resposta do início: o id e a URL de PUT assinada para o PDF.</summary>
/// <param name="UrlDeEnvio">URL de PUT assinada; credencial de acesso, de validade curta.</param>
/// <param name="TipoDeMidia">O <c>Content-Type</c> que o PUT precisa enviar.</param>
/// <param name="ExpiraEm">Fim da validade da URL.</param>
public sealed record InstalacaoIniciadaDto(
    Guid Id,
    CodigoComRotulo<SituacaoDaInstalacao> Situacao,
    Uri UrlDeEnvio,
    string TipoDeMidia,
    DateTimeOffset ExpiraEm);

/// <summary>Tentativa de confirmar a instalação, para a auditoria. Nunca traz o código.</summary>
public sealed record TentativaDeInstalacaoDto(
    Guid Id,
    Guid? InstalacaoId,
    IdentidadeDto Autor,
    DateTimeOffset Instante,
    CodigoComRotulo<ResultadoDaTentativaDeInstalacao> Resultado);

/// <summary>
/// Gestor como a requisição o informou; campo ausente volta como recusa de gestores inválidos.
/// </summary>
/// <param name="Email">E-mail institucional do gestor, obrigatório: a revogação da concessão o pede de volta.</param>
/// <param name="Nome">Nome de exibição do gestor, opcional; a trilha o mostra.</param>
public sealed record IdentidadeInformadaDto(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Emissor,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? ContaId,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Email,
    string? Nome = null);

/// <summary>Corpo do <c>POST /api/autorizacao/instalacao</c>.</summary>
public sealed record IniciarInstalacaoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Informe exatamente dois gestores distintos.")]
    IReadOnlyList<IdentidadeInformadaDto?>? Gestores,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? NumeroDoDocumento,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Tamanho do PDF, em bytes: de 1 byte a 10 MB.")]
    long? TamanhoDoPdf);

/// <summary>Corpo do <c>POST /api/autorizacao/instalacao/{id}/documento/confirmacao</c>.</summary>
public sealed record ConfirmarDocumentoDaInstalacaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Etag);

/// <summary>Corpo do <c>POST /api/autorizacao/instalacao/confirmacao</c>.</summary>
public sealed record ConfirmarInstalacaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Codigo);
