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

    /// <summary>Confere o nome, o local e os períodos, e devolve todas as recusas de uma vez.</summary>
    internal static Result<DadosConferidosDaBanca> Conferir(DadosDoCadastroDaBanca informados)
    {
        string? nome = TextoOuNulo(informados.Nome);
        string? local = TextoOuNulo(informados.Local);
        ConferenciaDosPeriodosDeTrabalho periodos = new(informados.PeriodosDeTrabalho ?? [], informados.FaseOrganizadaEmChamadas);
        FieldError[] recusas = [.. RecusasDoNome(nome), .. RecusasDoLocal(local), .. periodos.Recusas()];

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

    // O caractere que não aparece como texto (a quebra de linha, por exemplo) vira espaço: não é motivo de recusa, e o banco não
    // guardaria o caractere nulo.
    private static string? TextoOuNulo(string? texto)
    {
        string aparado = TextoNormalizavel.AparadoEmNfc(CaracteresInvisiveis.Substituir(texto ?? string.Empty, ' '));
        return aparado.Length == 0 ? null : aparado;
    }
}
