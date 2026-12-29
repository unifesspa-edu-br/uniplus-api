namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Os fatos que mudam o estado desejado dos convites de uma finalidade.</summary>
public sealed record EstadoDesejadoDosConvites(long RevisaoDosConvidados, int NumeroDaRemarcacao,
    SituacaoDaSessaoParaConvites Situacao, Guid? ParticipacaoDaEntrevistaId)
{
    public override string ToString() => nameof(EstadoDesejadoDosConvites);
}
