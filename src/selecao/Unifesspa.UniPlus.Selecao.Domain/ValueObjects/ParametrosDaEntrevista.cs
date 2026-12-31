namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que a unidade que cuida das bancas define para as entrevistas de uma análise.</summary>
public sealed record ParametrosDaEntrevista
{
    private ParametrosDaEntrevista() { }

    /// <summary>Quantos minutos dura cada entrevista, a partir de 1.</summary>
    public int DuracaoEmMinutos { get; private init; }

    /// <summary>Quantos minutos de atraso se toleram da pessoa candidata, a partir de zero; nulo quando a unidade não definiu.</summary>
    public int? ToleranciaDeAtrasoDaPessoaCandidataEmMinutos { get; private init; }

    /// <summary>Quantos minutos de atraso se toleram da banca, a partir de zero; nulo quando a unidade não definiu.</summary>
    public int? ToleranciaDeAtrasoDaBancaEmMinutos { get; private init; }

    /// <summary>
    /// Com quantas horas de antecedência, no mínimo, a pessoa é avisada da entrevista, em horas inteiras, a partir de zero; nulo
    /// quando a unidade não definiu.
    /// </summary>
    public int? AntecedenciaMinimaDeAvisoEmHoras { get; private init; }

    /// <summary>A escolha da unidade sobre a gravação da discussão; nula quando não definida.</summary>
    public bool? DiscussaoGravada { get; private init; }

    /// <summary>Se a discussão é gravada, inclusive quando não há escolha definida.</summary>
    public bool GravaADiscussao => DiscussaoGravada ?? true;

    /// <summary>Confere os parâmetros informados pela unidade.</summary>
    /// <returns>Todas as recusas, na ordem dos parâmetros desta chamada, ou os parâmetros.</returns>
    public static Result<ParametrosDaEntrevista> Conferir(
        int? duracaoEmMinutos, int? toleranciaDeAtrasoDaPessoaCandidataEmMinutos, int? toleranciaDeAtrasoDaBancaEmMinutos,
        int? antecedenciaMinimaDeAvisoEmHoras, bool? discussaoGravada)
    {
        FieldError[] recusas =
        [
            .. RecusasDaDuracao(duracaoEmMinutos),
            .. RecusasDaToleranciaDaPessoaCandidata(toleranciaDeAtrasoDaPessoaCandidataEmMinutos),
            .. RecusasDaToleranciaDaBanca(toleranciaDeAtrasoDaBancaEmMinutos),
            .. RecusasDaAntecedencia(antecedenciaMinimaDeAvisoEmHoras),
        ];
        return recusas.Length > 0
            ? Result<ParametrosDaEntrevista>.ValidationFailure(recusas)
            : Result<ParametrosDaEntrevista>.Success(
                Gravados(duracaoEmMinutos!.Value, toleranciaDeAtrasoDaPessoaCandidataEmMinutos, toleranciaDeAtrasoDaBancaEmMinutos, antecedenciaMinimaDeAvisoEmHoras, discussaoGravada));
    }

    /// <summary>Os parâmetros que já foram conferidos quando se gravaram.</summary>
    internal static ParametrosDaEntrevista Gravados(
        int duracaoEmMinutos, int? toleranciaDeAtrasoDaPessoaCandidataEmMinutos, int? toleranciaDeAtrasoDaBancaEmMinutos,
        int? antecedenciaMinimaDeAvisoEmHoras, bool? discussaoGravada) => new()
        {
            DuracaoEmMinutos = duracaoEmMinutos,
            ToleranciaDeAtrasoDaPessoaCandidataEmMinutos = toleranciaDeAtrasoDaPessoaCandidataEmMinutos,
            ToleranciaDeAtrasoDaBancaEmMinutos = toleranciaDeAtrasoDaBancaEmMinutos,
            AntecedenciaMinimaDeAvisoEmHoras = antecedenciaMinimaDeAvisoEmHoras,
            DiscussaoGravada = discussaoGravada,
        };

    private static IEnumerable<FieldError> RecusasDaDuracao(int? minutos) =>
        minutos is >= 1 ? [] : [new("duracaoEmMinutos", CadastroDaBancaErrors.DuracaoDaEntrevistaInvalida())];

    private static IEnumerable<FieldError> RecusasDaToleranciaDaPessoaCandidata(int? minutos) =>
        minutos is < 0 ? [new("toleranciaDeAtrasoDaPessoaCandidataEmMinutos", CadastroDaBancaErrors.ToleranciaDeAtrasoDaPessoaCandidataInvalida())] : [];

    private static IEnumerable<FieldError> RecusasDaToleranciaDaBanca(int? minutos) =>
        minutos is < 0 ? [new("toleranciaDeAtrasoDaBancaEmMinutos", CadastroDaBancaErrors.ToleranciaDeAtrasoDaBancaInvalida())] : [];

    private static IEnumerable<FieldError> RecusasDaAntecedencia(int? horas) =>
        horas is < 0 ? [new("antecedenciaMinimaDeAvisoEmHoras", CadastroDaBancaErrors.AntecedenciaMinimaDeAvisoInvalida())] : [];
}
