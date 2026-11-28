namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Corpo da aprovação de uma etapa: <c>gestao_de_acessos</c> ou <c>protecao_de_dados</c>.</summary>
public sealed record AprovarEtapaDaVersaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Etapa);

/// <summary>Corpo da recusa de uma etapa, com o motivo obrigatório.</summary>
public sealed record RecusarEtapaDaVersaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Etapa,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Motivo);

/// <summary>Corpo do cancelamento da versão pendente, com o motivo obrigatório.</summary>
public sealed record CancelarVersaoDoPerfilRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Motivo);

/// <summary>
/// Corpo da remoção de permissões do perfil: as permissões a retirar da versão em vigor, o motivo obrigatório e a
/// categoria, que é opcional.
/// </summary>
public sealed record RemoverPermissoesRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] IReadOnlyList<string>? Permissoes,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Motivo,
    string? Categoria = null);
