namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public interface INotasDaDecisaoDeRecurso
{
    Task<bool> JaProcessadaAsync(Guid decisaoId, CancellationToken cancellationToken);
    Task<Guid?> ObterJulgamentoDaDecisaoAsync(Guid processoId, Guid decisaoId, CancellationToken cancellationToken);
    Task<JulgamentoDeRecurso?> ObterJulgamentoAsync(Guid processoId, Guid julgamentoId, CancellationToken cancellationToken);
    void Adicionar(NotasDaDecisaoDeRecurso notas, DecisaoComNotaProcessada processada);
    void Adicionar(ReenvioDaDecisaoSobreNota reenvio);
}
