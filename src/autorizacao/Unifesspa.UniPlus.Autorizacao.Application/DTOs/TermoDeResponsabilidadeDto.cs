namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Uma versão publicada do Termo de Confidencialidade e Responsabilidade. O resumo é o SHA-256, em hexadecimal minúsculo, dos bytes UTF-8 do
/// texto devolvido, que já vem normalizado: quem recebe recalcula o resumo sem normalizar de novo. O autor da publicação
/// fica gravado para auditoria e não é exposto.
/// </summary>
public sealed record VersaoDoTermoDto
{
    public required Guid Id { get; init; }

    public required int Numero { get; init; }

    public required string Texto { get; init; }

    public required string Resumo { get; init; }

    public required string Ato { get; init; }

    public required DateTimeOffset PublicadaEm { get; init; }

    /// <summary>A versão é a vigente agora.</summary>
    public required bool Vigente { get; init; }

    /// <summary>Se quem já tem acesso precisa aceitar esta versão.</summary>
    public required bool ExigeNovoAceiteDeQuemJaTemAcesso { get; init; }
}

/// <summary>Uma versão do termo como aparece no histórico, sem o texto.</summary>
public sealed record VersaoDoTermoResumoDto
{
    public required Guid Id { get; init; }

    public required int Numero { get; init; }

    public required string Resumo { get; init; }

    public required string Ato { get; init; }

    public required DateTimeOffset PublicadaEm { get; init; }

    /// <summary>A versão é a vigente agora.</summary>
    public required bool Vigente { get; init; }

    /// <summary>Se quem já tem acesso precisa aceitar esta versão.</summary>
    public required bool ExigeNovoAceiteDeQuemJaTemAcesso { get; init; }
}

/// <summary>Corpo do <c>POST /api/autorizacao/termos-de-responsabilidade/versoes</c>.</summary>
/// <param name="Texto">O texto da versão, com 200 a 20 000 caracteres depois de normalizado.</param>
/// <param name="Ato">O ato institucional que aprova a versão, com até 500 caracteres.</param>
/// <param name="ExigeNovoAceiteDeQuemJaTemAcesso">Se quem já tem acesso precisa aceitar a versão novamente.</param>
/// <param name="VersaoVigenteEsperadaId">
/// A versão vigente que a tela carregou; nula se não havia nenhuma. Se outra foi publicada depois, a publicação é recusada
/// com conflito.
/// </param>
public sealed record PublicarVersaoDoTermoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Texto,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Ato,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.DescricaoDaExigencia)] bool? ExigeNovoAceiteDeQuemJaTemAcesso,
    Guid? VersaoVigenteEsperadaId);
