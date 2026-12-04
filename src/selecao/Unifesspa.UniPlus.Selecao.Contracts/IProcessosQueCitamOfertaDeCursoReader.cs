namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Lê o processo seletivo que guarda a oferta pela identidade, em qualquer situação. O rascunho ainda não publicado cita a
/// oferta pelo código, e a conformidade e a publicação dele conferem a oferta de novo. Identifica apenas processos de leitura aberta.
/// </summary>
public interface IProcessosQueCitamOfertaDeCursoReader
{
    Task<ProcessosQueCitamOfertaDeCurso> ListarAsync(Guid ofertaCursoOrigemId, int quantidadeListada, CancellationToken cancellationToken = default);
}
