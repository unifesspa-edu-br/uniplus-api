namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A presença ou a falta de uma pessoa, como veio no pedido. O dado ausente ou recusado chega nulo e não é conferido.</summary>
public sealed record PresencaPedida(Guid? ParticipacaoId, SituacaoDaPresenca? Situacao, Guid? MotivoId)
{
    // A situação é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(PresencaPedida);
}

/// <summary>Os registros de um pedido, todos da mesma sessão.</summary>
/// <param name="Registros">Os registros, na ordem do pedido; nenhum quando a quantidade foi recusada.</param>
/// <param name="JustificativaInformada">Se o pedido traz a justificativa da correção, mesmo que ela tenha sido recusada.</param>
/// <param name="Recusas">As recusas já encontradas no pedido, sem consultar o banco.</param>
public sealed record PresencasPedidas(IReadOnlyList<PresencaPedida> Registros, bool JustificativaInformada, IReadOnlyList<FieldError> Recusas)
{
    public override string ToString() => nameof(PresencasPedidas);
}

/// <summary>O que decide se os registros são aceitos, lido depois do último bloqueio.</summary>
/// <param name="Participacoes">As participações do pedido que ainda valem nesta sessão; a que falta aqui é recusada.</param>
/// <param name="MotivosDaFalta">Os motivos que o edital da chamada admite para a falta.</param>
/// <param name="ResultadoPublicado">Se já saiu resultado da etapa ou da fase da banca para a chamada.</param>
public sealed record PresencasLidas(
    IReadOnlyCollection<PresencaDaParticipacao> Participacoes, IReadOnlyCollection<Guid> MotivosDaFalta, bool ResultadoPublicado);

/// <summary>Uma participação vigente e o que já se registrou nela.</summary>
/// <param name="ParticipacaoId">A participação.</param>
/// <param name="UltimoNumero">O número do último registro dela, inclusive os que deixaram de valer; zero quando não há nenhum.</param>
/// <param name="Vigente">O registro que vale; nulo quando não há.</param>
public sealed record PresencaDaParticipacao(Guid ParticipacaoId, int UltimoNumero, PresencaNaSessao? Vigente);
