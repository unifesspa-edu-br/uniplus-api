namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Lê a declaração opcional da banca que julga o recurso.</summary>
public static class DeclaracaoDaBancaQueJulgaORecurso
{
    public static Result<BancaQueJulgaORecurso?> Ler(string? codigo)
    {
        if (codigo is null) return Result<BancaQueJulgaORecurso?>.Success(null);
        if (CatalogoDe<BancaQueJulgaORecurso>.TentarObter(codigo, out BancaQueJulgaORecurso valor)) return Result<BancaQueJulgaORecurso?>.Success(valor);
        return Result<BancaQueJulgaORecurso?>.ValidationFailure([new("bancaQueJulgaORecurso", new DomainError(BancaErrorCodes.BancaQueJulgaORecursoInvalida, "A banca que julga o recurso não é reconhecida."))]);
    }
}
