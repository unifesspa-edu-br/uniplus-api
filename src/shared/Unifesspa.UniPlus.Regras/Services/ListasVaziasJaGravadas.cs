namespace Unifesspa.UniPlus.Regras.Services;

using System.Collections.Frozen;
using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Identifica as listas vazias que já estavam gravadas.</summary>
public sealed class ListasVaziasJaGravadas
{
    private readonly bool _todas;
    private readonly FrozenSet<(string Dado, Operador Operador)> _gravadas;

    private ListasVaziasJaGravadas(bool todas, IEnumerable<(string Dado, Operador Operador)> gravadas)
    {
        _todas = todas;
        _gravadas = gravadas.ToFrozenSet();
    }

    public static ListasVaziasJaGravadas Nenhuma { get; } = new(false, []);

    public static ListasVaziasJaGravadas Todas { get; } = new(true, []);

    public static ListasVaziasJaGravadas De(IEnumerable<CondicaoDnf> gravadas)
    {
        ArgumentNullException.ThrowIfNull(gravadas);
        return new(false, gravadas.Where(TemListaVazia).Select(static c => (c.Dado, c.Operador)));
    }

    public bool Aceita(CondicaoDnf condicao)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        return TemListaVazia(condicao) && (_todas || _gravadas.Contains((condicao.Dado, condicao.Operador)));
    }

    private static bool TemListaVazia(CondicaoDnf condicao) =>
        condicao.Operador is Operador.AlgumDe or Operador.NenhumDe
        && condicao.Valor.ValueKind == JsonValueKind.Array && condicao.Valor.GetArrayLength() == 0;
}
