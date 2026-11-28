namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Cursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Cria um curso — matriz curricular pura: código (chave natural), nome, grau e
/// nível de ensino (texto livre obrigatório) e o código do grupo de área do ENEM,
/// opcional (um dos quatro grupos da Resolução nº 805/2024/Consepe; o rótulo é posto
/// pelo sistema). Código e-MEC, local e
/// unidade pertencem à <c>OfertaCurso</c> (#749), não aqui. O ator de auditoria
/// (<c>created_by</c>) é carimbado server-side via <c>IUserContext</c>, não no payload.
/// </summary>
/// <remarks>
/// <c>Codigo</c>, <c>Nome</c>, <c>Grau</c> e <c>NivelEnsino</c> são <c>string?</c>,
/// não <c>string</c> (ADR-0125): sem validator FluentValidation garantindo
/// não-nulo a montante, o model binding automático do <c>[ApiController]</c>
/// interceptaria um campo ausente/nulo com um 400 genérico do ASP.NET, antes de
/// o domínio rodar.
/// </remarks>
public sealed record CriarCursoCommand(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Codigo,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Grau,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? NivelEnsino,
    [property: VocabularioFechado(GrupoCurso.Tecnologica, GrupoCurso.HumanisticaI, GrupoCurso.HumanisticaII, GrupoCurso.SaudeEBiologicas)]
    string? GrupoAreaEnem = null) : ICommand<Result<Guid>>;
