namespace Unifesspa.UniPlus.Ingresso.Domain.Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

using ValueObjects;

public sealed class Convocacao : SoftDeletableEntity
{
    public Guid ChamadaId { get; private set; }
    public Guid InscricaoId { get; private set; }
    public ProtocoloConvocacao Protocolo { get; private set; } = null!;
    public StatusConvocacao Status { get; private set; }
    public int Posicao { get; private set; }
    public GrupoDeVagasDeOrigem GrupoDeVagasDeOrigem { get; private set; } = null!;
    public TipoDaConvocacao Tipo { get; private set; }
    public DateTimeOffset? DataManifestacao { get; private set; }

    private Convocacao() { }

    private Convocacao(
        Guid chamadaId,
        Guid inscricaoId,
        ProtocoloConvocacao protocolo,
        int posicao,
        GrupoDeVagasDeOrigem grupoDeVagasDeOrigem,
        TipoDaConvocacao tipo)
    {
        ChamadaId = chamadaId;
        InscricaoId = inscricaoId;
        Protocolo = protocolo;
        Status = StatusConvocacao.Pendente;
        Posicao = posicao;
        GrupoDeVagasDeOrigem = grupoDeVagasDeOrigem.ParaNovoDono();
        Tipo = tipo;
    }

    internal static Convocacao Criar(
        Guid chamadaId, Guid inscricaoId, ProtocoloConvocacao protocolo, int posicao,
        GrupoDeVagasDeOrigem grupoDeVagasDeOrigem, TipoDaConvocacao tipo)
    {
        ArgumentNullException.ThrowIfNull(protocolo);
        ArgumentNullException.ThrowIfNull(grupoDeVagasDeOrigem);
        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        return new Convocacao(chamadaId, inscricaoId, protocolo, posicao, grupoDeVagasDeOrigem, tipo);
    }

    public void Aceitar(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Status = StatusConvocacao.Aceita;
        DataManifestacao = clock.GetUtcNow();
    }

    public void Recusar(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Status = StatusConvocacao.Recusada;
        DataManifestacao = clock.GetUtcNow();
    }

    public void MarcarComoNaoCompareceu() =>
        Status = StatusConvocacao.NaoCompareceu;

    public void Expirar() =>
        Status = StatusConvocacao.Expirada;
}
