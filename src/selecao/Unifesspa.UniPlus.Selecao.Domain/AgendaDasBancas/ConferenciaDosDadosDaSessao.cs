namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As conferências do período e do local, comuns a agendar e a alterar. O extremo não informado não é conferido.</summary>
internal static class ConferenciaDosDadosDaSessao
{
    private const string Inicio = "inicio";

    internal static IEnumerable<FieldError> DoPeriodo(JanelaDeTempo periodo, DateTimeOffset agora)
    {
        if (!EhFuturo(periodo.Inicio, agora))
        {
            yield return new(Inicio, SessaoDaBancaErrors.InicioNaoFuturo());
        }

        if (periodo.Fim <= periodo.Inicio)
        {
            yield return new("termino", SessaoDaBancaErrors.TerminoNaoPosteriorAoInicio());
        }
    }

    /// <summary>O primeiro dia só se confere sobre o início aceito.</summary>
    internal static IEnumerable<FieldError> DoPrimeiroDia(JanelaDeTempo periodo, PrimeiroDiaPermitido primeiroDia, DateTimeOffset agora) =>
        periodo.Inicio is { } inicio && EhFuturo(inicio, agora) && !primeiroDia.Admite(inicio)
            ? [new(Inicio, SessaoDaBancaErrors.AntesDoDiaPermitido(primeiroDia.Dia))]
            : [];

    internal static IEnumerable<FieldError> DaBanca(BancaNoHorario banca, JanelaDeTempo periodo, string? campo, DateTimeOffset? agora = null)
    {
        if (periodo.Inicio is not { } inicio || periodo.Fim is not { } fim || fim <= inicio || (agora.HasValue && !EhFuturo(inicio, agora.Value))) { return []; }
        FaltaNaBanca? falta = banca.FaltaEntre(inicio, fim);
        return falta is null ? [] : [new(campo, SessaoDaBancaErrors.BancaIncompletaNoHorario(falta.Titulares, falta.Presidencia))];
    }

    /// <summary>A sessão presencial exige o local, e a videoconferência não o tem.</summary>
    internal static IEnumerable<FieldError> DoLocal(string? local, FormaDaSessao forma) =>
        forma == FormaDaSessao.Presencial ? DoLocalPresencial(local) : DoLocalNaVideoconferencia(local);

    private static bool EhFuturo(DateTimeOffset? inicio, DateTimeOffset agora) => inicio is null || inicio > agora;

    private static IEnumerable<FieldError> DoLocalPresencial(string? local)
    {
        if (local is null)
        {
            yield return new("local", SessaoDaBancaErrors.LocalAusente());
        }
        else if (local.Length > SessaoAgendada.ComprimentoMaximoDoLocal || local.Contains('\0', StringComparison.Ordinal))
        {
            yield return new("local", SessaoDaBancaErrors.LocalInvalido());
        }
    }

    private static IEnumerable<FieldError> DoLocalNaVideoconferencia(string? local) =>
        local is null ? [] : [new("local", SessaoDaBancaErrors.LocalNaVideoconferencia())];
}
