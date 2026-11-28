namespace Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Command que atualiza uma <c>ObrigatoriedadeLegal</c> existente. Semântica
/// full-replace (ADR-0058 Emenda 1): todos os campos são aplicados
/// literalmente — caller deve repassar valores correntes dos opcionais que
/// quer preservar. URI estável (mesmo <see cref="Id"/>); auditoria via
/// <c>historicos_da_obrigatoriedade</c>.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1056:URI-like properties should not be strings",
    Justification = "AtoNormativoUrl é payload textual de citação normativa.")]
[SuppressMessage(
    "Design",
    "CA1054:URI-like parameters should not be strings",
    Justification = "Construtor do record propaga o tipo string do payload — ver justificativa acima.")]
public sealed record AtualizarObrigatoriedadeLegalCommand(
    Guid Id,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? TipoProcessoCodigo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<CategoriaObrigatoriedade>] string? Categoria,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? RegraCodigo,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] PredicadoObrigatoriedade? Predicado,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? DescricaoHumana,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? BaseLegal,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] DateOnly? VigenciaInicio,
    DateOnly? VigenciaFim = null,
    string? AtoNormativoUrl = null,
    string? PortariaInternaCodigo = null) : ICommand<Result>, IObrigatoriedadeLegalDoComando
{
    public TextoNormativo ComoTextoNormativo() => new(DescricaoHumana, BaseLegal, AtoNormativoUrl, PortariaInternaCodigo);
}
