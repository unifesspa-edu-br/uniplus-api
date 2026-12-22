namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>As inscrições a que um pedido de parecer da banca se refere, na ordem em que foram informadas.</summary>
public sealed class InscricoesDoPedidoDeParecer
{
    public const int Limite = 1000;

    internal const string Campo = "inscricaoIds";

    public InscricoesDoPedidoDeParecer(IReadOnlyList<Guid>? ids) => Ids = Array.AsReadOnly<Guid>([.. ids ?? []]);

    public IReadOnlyList<Guid> Ids { get; }

    /// <summary>As recusas da lista, todas juntas; a inscrição repetida é apontada em cada posição depois da primeira.</summary>
    public IReadOnlyList<FieldError> Recusas()
    {
        List<FieldError> recusas = [];
        if (Ids.Count == 0)
            recusas.Add(Recusa(Campo, ParecerDaInscricaoErrorCodes.SemInscricoes, "Informe ao menos uma inscrição."));
        if (Ids.Count > Limite)
            recusas.Add(Recusa(Campo, ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite,
                $"O pedido aceita no máximo {Limite.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} inscrições."));
        HashSet<Guid> vistas = [];
        for (int i = 0; i < Ids.Count; i++)
            if (!vistas.Add(Ids[i]))
                recusas.Add(Recusa($"{Campo}[{i}]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas, "A inscrição aparece mais de uma vez no pedido."));
        return recusas;
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
