namespace Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Uma banca, do edital ou cadastrada pela unidade, e onde ela trabalha.</summary>
/// <param name="ProcessoId">O processo seletivo.</param>
/// <param name="FaseId">A fase em que a banca trabalha.</param>
/// <param name="EtapaId">A etapa em que a banca trabalha; nula quando ela trabalha na própria fase.</param>
/// <param name="BancaId">A banca.</param>
public sealed record BancaNoLugar(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId)
{
    internal (Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) ParaOAcesso() => (ProcessoId, FaseId, EtapaId, BancaId);
}
