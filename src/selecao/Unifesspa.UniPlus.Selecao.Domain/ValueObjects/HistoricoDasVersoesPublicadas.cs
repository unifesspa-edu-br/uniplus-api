namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public sealed class HistoricoDasVersoesPublicadas
{
    private HistoricoDasVersoesPublicadas(DadosDasVersoesPublicadas? dados, DomainError? falha)
    {
        Dados = dados;
        Falha = falha;
    }

    public DadosDasVersoesPublicadas? Dados { get; }

    public DomainError? Falha { get; }

    public static HistoricoDasVersoesPublicadas AntesDaPrimeiraPublicacao => new(null, null);

    public static HistoricoDasVersoesPublicadas Lido(DadosDasVersoesPublicadas? dados) => new(dados, null);

    public static HistoricoDasVersoesPublicadas Ilegivel(DomainError falha)
    {
        ArgumentNullException.ThrowIfNull(falha);
        return new(null, falha);
    }

    public bool Garante(CodigoDoFormulario formulario, string dado) =>
        Falha is null && (Dados is null || Dados.Garante(formulario, dado));
}
