namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A sessão em que está a participação, com a banca dela. A participação não muda de sessão.</summary>
public sealed record SessaoDaParticipacao(Guid SessaoId, Guid BancaId);

/// <summary>O que da sessão o aviso à pessoa convocada precisa saber. Os links da sala não fazem parte.</summary>
public sealed record SessaoParaAvisar(
    Guid ProcessoSeletivoId,
    Guid BancaId,
    FormaDaSessao Forma,
    DateTimeOffset IniciaEm,
    DateTimeOffset TerminaEm,
    DateTimeOffset AgendadaEm,
    int NumeroDoAviso);

/// <summary>Uma participação anterior da mesma avaliação, com o número do aviso da sessão em que ela está.</summary>
public sealed record ParticipacaoAnteriorAvisada(Guid ParticipacaoId, int NumeroDoAviso);

/// <summary>A participação sobre a qual avisar a pessoa.</summary>
/// <param name="ParticipacaoId">A participação.</param>
/// <param name="InscricaoId">A inscrição de quem participa.</param>
/// <param name="Vigente">Se nenhuma outra participação a sucedeu.</param>
/// <param name="TemParticipacaoAnterior">Se a participação sucede outra.</param>
/// <param name="Sessao">A sessão da participação.</param>
/// <param name="Anteriores">As outras participações da mesma avaliação.</param>
public sealed record ParticipacaoParaAvisar(
    Guid ParticipacaoId,
    Guid InscricaoId,
    bool Vigente,
    bool TemParticipacaoAnterior,
    SessaoParaAvisar Sessao,
    IReadOnlyList<ParticipacaoAnteriorAvisada> Anteriores);
