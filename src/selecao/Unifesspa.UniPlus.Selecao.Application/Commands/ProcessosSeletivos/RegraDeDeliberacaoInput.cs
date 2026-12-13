namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Domain.Enums;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A regra de deliberação que o edital declara para uma banca: composição e campos da votação.
/// A votação colegiada vale para todas as decisões; no ato individual, pode ser declarada para o julgamento do recurso,
/// com quórum, critério e encerramento juntos, ou nenhum deles. O modo ausente ou nulo chega ao domínio, que o recusa (422) com o
/// código do modo de deliberação, junto das demais recusas da banca.
/// </summary>
public sealed record RegraDeDeliberacaoInput
{
    [ObrigatorioNoContrato]
    [Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [AceitaCodigosDe<ModoDeDeliberacao>]
    public string? Modo { get; init; }

    [Description("Número exato de titulares; use este campo ou a faixa de integrantes.")]
    public int? Integrantes { get; init; }

    [ObrigatorioNoContrato]
    [Description("Obrigatório; ausente ou nulo é recusado (422).")]
    public int? Suplentes { get; init; }

    public FaixaDeIntegrantes? FaixaDeIntegrantes { get; init; }

    public bool? TemVicePresidente { get; init; }

    public int? Quorum { get; init; }

    [AceitaCodigosDe<CriterioDeVotacao>]
    public string? Criterio { get; init; }

    [AceitaCodigosDe<DesempateDaVotacao>]
    public string? Desempate { get; init; }

    [AceitaCodigosDe<EncerramentoDaVotacao>]
    public string? Encerramento { get; init; }

    [AceitaCodigosDe<ResultadoSemUnanimidade>]
    public string? SemUnanimidade { get; init; }

    internal DeclaracaoDaDeliberacao ParaDeclaracao() =>
        new(Modo, Integrantes, Suplentes, new(Quorum, Criterio, Desempate, Encerramento, SemUnanimidade), FaixaDeIntegrantes, TemVicePresidente);
}
