namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Cria um termo de consentimento/declaração no catálogo (termos imunes após a publicação, UNI-REQ-0086).
/// Nasce sempre <c>EM_ELABORACAO</c>, com rascunho vazio ou com campos iniciais —
/// marcar revisado e promover são operações explícitas subsequentes.
/// </summary>
/// <remarks>
/// <c>Nome</c> é <c>string?</c>, não <c>string</c> (ADR-0125): sem valor default,
/// para o schema OpenAPI continuar listando-o como obrigatório; nulo, para o
/// campo ausente escapar do <c>[ApiController]</c> e chegar à validação de
/// domínio.
/// </remarks>
public sealed record CriarTermoConsentimentoCommand(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    string? TextoRascunho = null,
    string? BaseLegalRascunho = null,
    [property: AceitaCodigosDe<FormaAceite>] string? FormaAceiteRascunho = null) : ICommand<Result<Guid>>;
