namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>O estado da agenda necessário à reconciliação de convites, para uso interno em Seleção.</summary>
public sealed record SessaoParaReconciliarConvites(Guid SessaoId, DateTimeOffset IniciaEm, DateTimeOffset TerminaEm,
    int VersaoDaSessao, int NumeroDaRemarcacao, Guid? ParticipacaoVigenteId, SituacaoDaSessaoParaConvites Situacao)
{
    public override string ToString() => nameof(SessaoParaReconciliarConvites);
}
