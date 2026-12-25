namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Os dados do cadastro da banca já conferidos e na forma em que se gravam.</summary>
internal sealed record DadosConferidosDaBanca
{
    private DadosConferidosDaBanca() { }

    internal required string Nome { get; init; }

    internal required string? Local { get; init; }

    internal required IReadOnlyList<PeriodoConferido> Periodos { get; init; }

    /// <summary>Confere o nome, o local, os períodos e os horários de quem integra a banca, e devolve todas as recusas de uma vez.</summary>
    /// <param name="informados">O que a unidade informou.</param>
    /// <param name="gravados">Os horários que a banca já tem, que não se comparam de novo com o cronograma.</param>
    internal static Result<DadosConferidosDaBanca> Conferir(
        DadosDoCadastroDaBanca informados, IReadOnlyCollection<PeriodoDeTrabalho> gravados)
    {
        string? nome = TextoOuNulo(informados.Nome);
        string? local = TextoOuNulo(informados.Local);
        ConferenciaDosPeriodosDeTrabalho periodos = new(informados, gravados);
        FieldError[] recusas = [.. RecusasDoNome(nome), .. RecusasDoLocal(local), .. periodos.Recusas(), .. RecusasDosHorarios(periodos, informados.Integrantes)];

        return recusas.Length > 0
            ? Result<DadosConferidosDaBanca>.ValidationFailure(recusas)
            : Result<DadosConferidosDaBanca>.Success(new() { Nome = nome!, Local = local, Periodos = periodos.EmOrdem() });
    }

    private static IEnumerable<FieldError> RecusasDoNome(string? nome)
    {
        if (nome is null)
        {
            yield return new("nome", CadastroDaBancaErrors.NomeObrigatorio());
        }
        else if (nome.Length > CadastroDaBanca.MaximoDeCaracteresDoNome)
        {
            yield return new("nome", CadastroDaBancaErrors.NomeAcimaDoLimite());
        }
    }

    private static IEnumerable<FieldError> RecusasDoLocal(string? local)
    {
        if (local?.Length > CadastroDaBanca.MaximoDeCaracteresDoLocal)
        {
            yield return new("local", CadastroDaBancaErrors.LocalAcimaDoLimite());
        }
    }

    // Só os períodos com horário e chamada aceitos se comparam com os das outras bancas; sem nenhum deles, não há horário a comparar.
    private static IEnumerable<FieldError> RecusasDosHorarios(ConferenciaDosPeriodosDeTrabalho periodos, IntegrantesDaBanca? integrantes)
    {
        if (periodos.Comparaveis() is { } comparaveis && integrantes?.TeriamHorarioCoincidente(comparaveis) == true)
        {
            yield return new("periodosDeTrabalho", CadastroDaBancaErrors.IntegranteComHorarioCoincidente());
        }
    }

    // O caractere que não aparece como texto (a quebra de linha, por exemplo) vira espaço: não é motivo de recusa, e o banco não
    // guardaria o caractere nulo.
    private static string? TextoOuNulo(string? texto)
    {
        string aparado = TextoNormalizavel.AparadoEmNfc(CaracteresInvisiveis.Substituir(texto ?? string.Empty, ' '));
        return aparado.Length == 0 ? null : aparado;
    }
}
