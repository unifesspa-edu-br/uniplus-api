namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>A geração desejada de uma sala, com identidade estável durante a remarcação.</summary>
public sealed class RevisaoDosConvitesDaSessao
{
    private RevisaoDosConvitesDaSessao()
    {
    }

    public Guid SessaoId { get; private init; }
    public FinalidadeDosConvitesDaSessao Finalidade { get; private init; }
    public long Numero { get; private set; }
    public long RevisaoDosConvidados { get; private set; }
    public int NumeroDaRemarcacao { get; private set; }
    public SituacaoDaSessaoParaConvites Situacao { get; private set; }
    public Guid? ParticipacaoDaEntrevistaId { get; private set; }

    public static RevisaoDosConvitesDaSessao Iniciar(Guid sessaoId, FinalidadeDosConvitesDaSessao finalidade) =>
        new() { SessaoId = sessaoId, Finalidade = finalidade };

    public long? Atualizar(long revisaoEsperada, EstadoDesejadoDosConvites desejo)
    {
        ArgumentNullException.ThrowIfNull(desejo);
        if (revisaoEsperada != Numero || desejo.RevisaoDosConvidados < RevisaoDosConvidados)
            return null;

        if (Numero > 0 && desejo == new EstadoDesejadoDosConvites(RevisaoDosConvidados, NumeroDaRemarcacao, Situacao, ParticipacaoDaEntrevistaId))
            return Numero;

        Numero = checked(Numero + 1);
        RevisaoDosConvidados = desejo.RevisaoDosConvidados;
        NumeroDaRemarcacao = desejo.NumeroDaRemarcacao;
        Situacao = desejo.Situacao;
        ParticipacaoDaEntrevistaId = desejo.ParticipacaoDaEntrevistaId;
        return Numero;
    }
}
