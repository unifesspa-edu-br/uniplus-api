namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que os convocados enviaram e as análises a que cada um já foi.</summary>
internal sealed record SituacaoDosConvocados(
    ILookup<Guid, SituacaoDoPreenchimentoDaConvocacao> Envios, ILookup<Guid, Guid> Encaminhadas)
{
    internal bool TemBanca(Guid convocacaoId, AnaliseNoLugar analise) => Encaminhadas[convocacaoId].Contains(analise.Id);

    internal bool EnvioConcluido(Guid convocacaoId, LugarQueRecebeConvocados lugar) =>
        lugar.EnvioConcluido(SituacaoDoPreenchimentoDaConvocacao.EnviadosNa(convocacaoId, Envios[convocacaoId]));
}
