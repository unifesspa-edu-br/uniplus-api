namespace Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Onde está a análise que a unidade consulta ou define.</summary>
/// <param name="ProcessoId">O processo seletivo.</param>
/// <param name="FaseId">A fase em que a análise acontece.</param>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="BancaDeclaradaId">A primeira banca que o edital declara para a análise.</param>
public sealed record LugarDaAnalise(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaDeclaradaId)
{
    internal (Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) ParaOAcesso() => (ProcessoId, FaseId, EtapaId, BancaDeclaradaId);
}
