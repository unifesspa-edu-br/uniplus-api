namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Se uma ação sobre a sessão é permitida agora e, quando não é, o motivo em texto pronto para a tela.</summary>
public sealed record AcaoDaSessao
{
    private AcaoDaSessao(string? motivo) => Motivo = motivo;

    public bool Permitida => Motivo is null;

    public string? Motivo { get; }

    /// <summary>Se o pedido precisa trazer o motivo da remarcação; sempre falso nas ações que não remarcam.</summary>
    public bool ExigeMotivoDaRemarcacao { get; private init; }

    internal static AcaoDaSessao De(DomainError? recusa) => new(recusa?.Message);

    internal static AcaoDaSessao DeRemarcacao(DomainError? recusa, SituacaoParaRemarcar situacao) =>
        new(recusa?.Message) { ExigeMotivoDaRemarcacao = recusa is null && situacao == SituacaoParaRemarcar.ExigeMotivo };
}

/// <summary>O que se pode fazer agora com a sessão, pelas mesmas regras que recusam o pedido.</summary>
/// <param name="AlterarDados">Mudar o início, o término e o local.</param>
/// <param name="AlterarHorario">Mudar o início ou o término da sessão.</param>
/// <param name="IncluirParticipantes">Incluir uma pessoa que nunca esteve na sessão.</param>
/// <param name="PassarParticipantes">Passar alguém desta sessão para outra, só pelo momento dela; <see cref="Entities.SessaoAgendada.RemarcarPessoa"/> responde por pessoa.</param>
public sealed record AcoesDaSessao(AcaoDaSessao AlterarDados, AcaoDaSessao AlterarHorario, AcaoDaSessao IncluirParticipantes, AcaoDaSessao PassarParticipantes);
