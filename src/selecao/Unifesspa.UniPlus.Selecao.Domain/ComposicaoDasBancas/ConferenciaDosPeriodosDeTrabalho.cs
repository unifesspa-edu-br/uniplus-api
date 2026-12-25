namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere os períodos de trabalho de uma banca: cada um tem início e término depois do início e diz a chamada, a partir de 1, só na
/// fase organizada em chamadas; e dois deles não coincidem nem em parte, mesmo em chamadas diferentes. O término pode encostar no
/// início do seguinte.
/// </summary>
internal sealed class ConferenciaDosPeriodosDeTrabalho(IReadOnlyList<PeriodoDeTrabalhoInformado?> informados, bool faseOrganizadaEmChamadas)
{
    // Cada período com a posição em que veio, para a recusa apontar o que a pessoa escreveu.
    private readonly (int Posicao, PeriodoConferido? Periodo, DomainError? Recusa)[] _lidos =
        [.. informados.Select((informado, posicao) => Ler(posicao, informado, faseOrganizadaEmChamadas))];

    /// <summary>As recusas de cada período e, entre os que não têm recusa própria, as dos que coincidem.</summary>
    internal IReadOnlyList<FieldError> Recusas() =>
    [
        .. _lidos.Where(static lido => lido.Recusa is not null).Select(static lido => new FieldError(Campo(lido.Posicao), lido.Recusa!)),
        .. PosicoesSobrepostas().Order().Select(static posicao => new FieldError(Campo(posicao), CadastroDaBancaErrors.PeriodosDeTrabalhoSobrepostos())),
    ];

    /// <summary>Os períodos em ordem de início, quando nenhum foi recusado.</summary>
    internal IReadOnlyList<PeriodoConferido> EmOrdem() => [.. _lidos.Select(static lido => lido.Periodo!).OrderBy(static periodo => periodo.IniciaEm)];

    /// <summary>
    /// Os períodos sem recusa própria, para comparar com os de outras bancas; vazio quando nenhum período foi informado, e nulo quando
    /// todos os informados foram recusados.
    /// </summary>
    internal IReadOnlyList<PeriodoDeTrabalho>? Comparaveis()
    {
        PeriodoDeTrabalho[] semRecusa = [.. _lidos.Select(static lido => lido.Periodo).OfType<PeriodoConferido>()
            .Select(static periodo => new PeriodoDeTrabalho(periodo.IniciaEm, periodo.TerminaEm))];
        return semRecusa.Length == 0 && _lidos.Length > 0 ? null : semRecusa;
    }

    // Em ordem de início, um período coincide com algum anterior quando começa antes do maior término já visto.
    private IEnumerable<int> PosicoesSobrepostas()
    {
        DateTimeOffset maiorTermino = DateTimeOffset.MinValue;
        foreach ((int posicao, PeriodoConferido? periodo, _) in _lidos.Where(static lido => lido.Periodo is not null).OrderBy(static lido => lido.Periodo!.IniciaEm))
        {
            if (periodo!.IniciaEm < maiorTermino)
            {
                yield return posicao;
            }

            maiorTermino = periodo.TerminaEm > maiorTermino ? periodo.TerminaEm : maiorTermino;
        }
    }

    private static (int Posicao, PeriodoConferido? Periodo, DomainError? Recusa) Ler(
        int posicao, PeriodoDeTrabalhoInformado? informado, bool faseOrganizadaEmChamadas)
    {
        if (JanelaDeTempo.EmUtc(informado?.IniciaEm) is not { } inicio || JanelaDeTempo.EmUtc(informado?.TerminaEm) is not { } termino)
        {
            return (posicao, null, CadastroDaBancaErrors.PeriodoSemInicioOuTermino());
        }

        if (termino <= inicio)
        {
            return (posicao, null, CadastroDaBancaErrors.PeriodoComTerminoAntesDoInicio());
        }

        return RecusaDaChamada(informado!.NumeroDaChamada, faseOrganizadaEmChamadas) is { } recusa
            ? (posicao, null, recusa)
            : (posicao, new PeriodoConferido(informado.NumeroDaChamada, inicio, termino), null);
    }

    private static DomainError? RecusaDaChamada(int? numero, bool faseOrganizadaEmChamadas) => (numero, faseOrganizadaEmChamadas) switch
    {
        (null, true) => CadastroDaBancaErrors.PeriodoSemChamada(),
        (not null, false) => CadastroDaBancaErrors.PeriodoComChamadaEmFaseSemChamadas(),
        ( < 1, true) => CadastroDaBancaErrors.PeriodoComChamadaInvalida(),
        _ => null,
    };

    private static string Campo(int posicao) => $"periodosDeTrabalho[{posicao}]";
}
