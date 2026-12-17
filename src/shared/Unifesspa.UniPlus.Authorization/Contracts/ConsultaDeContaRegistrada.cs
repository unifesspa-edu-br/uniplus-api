namespace Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// O que o registro de acesso guarda, além da decisão, sobre uma consulta de conta pelo CPF: o momento da entrada, a
/// situação da busca e, quando o lugar da banca não se resolve, a banca que foi solicitada. Nunca leva o CPF, o índice
/// dele, o nome nem o identificador da conta procurada.
/// </summary>
public sealed record ConsultaDeContaRegistrada
{
    /// <summary>Momento da entrada: o início da busca ou o desfecho dela.</summary>
    public MomentoDaConsultaDeConta Momento { get; }

    /// <summary>Situação da busca; ausente na entrada de início, porque a busca ainda não terminou.</summary>
    public SituacaoDaBuscaDeConta? Situacao { get; }

    /// <summary>
    /// Banca informada no endereço, guardada à parte quando o lugar dela não se resolve e o registro fica sem
    /// identificador de recurso; ausente quando a banca se resolve.
    /// </summary>
    public Guid? BancaSolicitadaId { get; }

    private ConsultaDeContaRegistrada(MomentoDaConsultaDeConta momento, SituacaoDaBuscaDeConta? situacao, Guid? bancaSolicitadaId)
    {
        Momento = momento;
        Situacao = situacao;
        BancaSolicitadaId = bancaSolicitadaId;
    }

    /// <summary>A entrada gravada antes de a busca ser enviada ao emissor.</summary>
    public static ConsultaDeContaRegistrada Inicio() => new(MomentoDaConsultaDeConta.Inicio, null, null);

    /// <summary>A entrada com o desfecho da consulta.</summary>
    /// <param name="situacao">O que a busca concluiu.</param>
    /// <param name="bancaSolicitadaId">A banca do endereço, só quando o lugar dela não se resolveu.</param>
    public static ConsultaDeContaRegistrada Final(SituacaoDaBuscaDeConta situacao, Guid? bancaSolicitadaId = null)
    {
        if (!Enum.IsDefined(situacao))
        {
            throw new ArgumentOutOfRangeException(nameof(situacao), situacao, "A situação da busca de conta não é conhecida.");
        }

        return bancaSolicitadaId == Guid.Empty
            ? throw new ArgumentException("A banca solicitada não pode ser um identificador vazio.", nameof(bancaSolicitadaId))
            : new(MomentoDaConsultaDeConta.Final, situacao, bancaSolicitadaId);
    }
}
