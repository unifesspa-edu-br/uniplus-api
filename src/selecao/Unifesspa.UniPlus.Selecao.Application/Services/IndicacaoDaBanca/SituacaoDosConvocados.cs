namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que os convocados enviaram e a banca que cada um já tem em cada análise.</summary>
internal sealed record SituacaoDosConvocados(ILookup<Guid, SituacaoDoPreenchimentoDaConvocacao> Envios,
    IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid> Bancas)
{
    internal bool TemBanca(Guid convocacaoId, AnaliseNoLugar analise) => Bancas.ContainsKey((convocacaoId, analise.Id));

    internal bool EnvioConcluido(Guid convocacaoId, LugarQueRecebeConvocados lugar) =>
        lugar.EnvioConcluido(SituacaoDoPreenchimentoDaConvocacao.EnviadosNa(convocacaoId, Envios[convocacaoId]));

    internal Guid? Banca(Guid convocacaoId, AnaliseNoLugar analise) =>
        Bancas.TryGetValue((convocacaoId, analise.Id), out Guid banca) ? banca : null;
}
