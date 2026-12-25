namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere os períodos de trabalho de uma banca: cada um tem início e término depois do início e diz a chamada, a partir de 1, só na
/// fase organizada em chamadas; o horário que a banca ainda não tem fica dentro do período do cronograma; e dois deles não coincidem
/// nem em parte, mesmo em chamadas diferentes. O término pode encostar no início do seguinte.
/// </summary>
internal sealed class ConferenciaDosPeriodosDeTrabalho(DadosDoCadastroDaBanca informados, IReadOnlyCollection<PeriodoDeTrabalho> gravados)
{
    // Cada período com a posição em que veio, para a recusa apontar o que a pessoa escreveu.
    private readonly (int Posicao, PeriodoConferido? Periodo, DomainError[] Recusas)[] _lidos =
        [.. (informados.PeriodosDeTrabalho ?? []).Select((informado, posicao) => Ler(posicao, informado, informados, gravados))];

    /// <summary>As recusas de cada período e, entre os que têm horário e chamada aceitos, as dos que coincidem.</summary>
    internal IReadOnlyList<FieldError> Recusas() =>
    [
        .. _lidos.SelectMany(static lido => lido.Recusas.Select(recusa => new FieldError(Campo(lido.Posicao), recusa))),
        .. PosicoesSobrepostas().Order().Select(static posicao => new FieldError(Campo(posicao), CadastroDaBancaErrors.PeriodosDeTrabalhoSobrepostos())),
    ];

    /// <summary>Os períodos em ordem de início, quando nenhum foi recusado.</summary>
    internal IReadOnlyList<PeriodoConferido> EmOrdem() => [.. _lidos.Select(static lido => lido.Periodo!).OrderBy(static periodo => periodo.IniciaEm)];

    /// <summary>
    /// Os períodos com horário e chamada aceitos, para comparar com os de outras bancas; vazio quando nenhum período foi informado, e
    /// nulo quando nenhum dos informados foi aceito.
    /// </summary>
    internal IReadOnlyList<PeriodoDeTrabalho>? Comparaveis()
    {
        PeriodoDeTrabalho[] aceitos = [.. _lidos.Select(static lido => lido.Periodo).OfType<PeriodoConferido>()
            .Select(static periodo => new PeriodoDeTrabalho(periodo.IniciaEm, periodo.TerminaEm))];
        return aceitos.Length == 0 && _lidos.Length > 0 ? null : aceitos;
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

    private static (int Posicao, PeriodoConferido? Periodo, DomainError[] Recusas) Ler(
        int posicao, PeriodoDeTrabalhoInformado? informado, DadosDoCadastroDaBanca dados, IReadOnlyCollection<PeriodoDeTrabalho> gravados)
    {
        if (JanelaDeTempo.EmUtc(informado?.IniciaEm) is not { } inicio || JanelaDeTempo.EmUtc(informado?.TerminaEm) is not { } termino)
        {
            return (posicao, null, [CadastroDaBancaErrors.PeriodoSemInicioOuTermino()]);
        }

        if (termino <= inicio)
        {
            return (posicao, null, [CadastroDaBancaErrors.PeriodoComTerminoAntesDoInicio()]);
        }

        DomainError? daChamada = RecusaDaChamada(informado!.NumeroDaChamada, dados.FaseOrganizadaEmChamadas);
        DomainError? doCronograma = RecusaDoCronograma(new(inicio, termino), dados.Limite, gravados);
        return (posicao, daChamada is null ? new(informado.NumeroDaChamada, inicio, termino) : null,
            [.. new[] { daChamada, doCronograma }.OfType<DomainError>()]);
    }

    private static DomainError? RecusaDaChamada(int? numero, bool faseOrganizadaEmChamadas) => (numero, faseOrganizadaEmChamadas) switch
    {
        (null, true) => CadastroDaBancaErrors.PeriodoSemChamada(),
        (not null, false) => CadastroDaBancaErrors.PeriodoComChamadaEmFaseSemChamadas(),
        ( < 1, true) => CadastroDaBancaErrors.PeriodoComChamadaInvalida(),
        _ => null,
    };

    // O horário que a banca já tem não se compara de novo: a retificação que encurta o cronograma não impede mudar o resto do cadastro.
    private static DomainError? RecusaDoCronograma(
        PeriodoDeTrabalho horario, LimiteDosPeriodosDeTrabalho? limite, IReadOnlyCollection<PeriodoDeTrabalho> gravados) =>
        limite is null || gravados.Contains(horario) || !FicaFora(horario, limite.Periodo)
            ? null
            : CadastroDaBancaErrors.PeriodoDeTrabalhoForaDoCronograma(limite);

    private static bool FicaFora(PeriodoDeTrabalho horario, JanelaDeTempo cronograma) =>
        cronograma.PosicaoDe(horario.Inicio) == PosicaoNaJanela.Antes || cronograma.PosicaoDe(horario.Fim) == PosicaoNaJanela.Depois;

    private static string Campo(int posicao) => $"periodosDeTrabalho[{posicao}]";
}
