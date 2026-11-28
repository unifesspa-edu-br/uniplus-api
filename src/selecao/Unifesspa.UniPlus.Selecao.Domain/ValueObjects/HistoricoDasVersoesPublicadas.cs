namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed class HistoricoDasVersoesPublicadas
{
    private HistoricoDasVersoesPublicadas(FatosDasVersoesPublicadas? fatos, DomainError? falha)
    {
        Fatos = fatos;
        Falha = falha;
    }

    public FatosDasVersoesPublicadas? Fatos { get; }

    public DomainError? Falha { get; }

    public static HistoricoDasVersoesPublicadas AntesDaPrimeiraPublicacao => new(null, null);

    public static HistoricoDasVersoesPublicadas Lido(FatosDasVersoesPublicadas? fatos) => new(fatos, null);

    public static HistoricoDasVersoesPublicadas Ilegivel(DomainError falha)
    {
        ArgumentNullException.ThrowIfNull(falha);
        return new(null, falha);
    }

    public bool Garante(CodigoDoFormulario formulario, string fato) =>
        Falha is null && (Fatos is null || Fatos.Garante(formulario, fato));
}
