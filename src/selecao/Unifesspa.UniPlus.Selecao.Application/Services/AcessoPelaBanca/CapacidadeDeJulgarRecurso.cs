namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Responde, sem registrar acesso, em quais bancas de recurso do processo a pessoa julga e em quais delas preside o julgamento.
/// É pergunta de capacidade e não vale como decisão: cada ato confere o acesso de novo.
/// </summary>
internal static class CapacidadeDeJulgarRecurso
{
    /// <summary>
    /// As bancas em que a pessoa pode julgar. A identidade incompleta recusa a consulta inteira, como em qualquer decisão de
    /// acesso; a presidência só se pergunta na banca em que a pessoa julga.
    /// </summary>
    internal static async Task<Result<IReadOnlyList<BancaDeRecursoDto>>> ConsultarAsync(
        ResolvedorDoAtoDaBancaDeRecurso resolvedor, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ContextoDoAtoDaBanca>> contextos = await resolvedor.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (contextos.IsFailure) return Result<IReadOnlyList<BancaDeRecursoDto>>.Failure(contextos.Error!);
        List<BancaDeRecursoDto> permitidas = [];
        foreach (ContextoDoAtoDaBanca contexto in contextos.Value!)
        {
            Result<BancaDeRecursoDto?> banca = await DaBancaAsync(verificador, processoId, contexto, cancellationToken).ConfigureAwait(false);
            if (banca.IsFailure) return Result<IReadOnlyList<BancaDeRecursoDto>>.Failure(banca.Error!);
            if (banca.Value is { } julgada) permitidas.Add(julgada);
        }

        return Result<IReadOnlyList<BancaDeRecursoDto>>.Success(permitidas);
    }

    private static async Task<Result<BancaDeRecursoDto?>> DaBancaAsync(
        IVerificadorDeAcesso verificador, Guid processoId, ContextoDoAtoDaBanca contexto, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso julgar = await CapacidadesNosAtosDoInep.PodeNoContextoAsync(
            verificador, processoId, contexto.Ato, PermissaoSelecao.RecursosJulgar, cancellationToken).ConfigureAwait(false);
        if (julgar is not ResultadoDoAcesso.Permitido) return SemBancaOuRecusa(julgar);

        ResultadoDoAcesso presidir = await CapacidadesNosAtosDoInep.PodeNoContextoAsync(
            verificador, processoId, contexto.Ato, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false);
        if (presidir is ResultadoDoAcesso.IdentidadeIncompleta) return SemBancaOuRecusa(presidir);

        return Result<BancaDeRecursoDto?>.Success(new(
            contexto.Ato.Fase.FaseId, contexto.Ato.Vinculos.BancaId, contexto.Citacao, presidir is ResultadoDoAcesso.Permitido));
    }

    private static Result<BancaDeRecursoDto?> SemBancaOuRecusa(ResultadoDoAcesso resultado) =>
        resultado is ResultadoDoAcesso.IdentidadeIncompleta
            ? Result<BancaDeRecursoDto?>.Failure(AcessoAoProcesso.Recusa(resultado))
            : Result<BancaDeRecursoDto?>.Success(null);
}
