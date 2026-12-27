namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>De que depende a banca começar cada julgamento: o fim do prazo de recurso e o reexame dos documentos reenviados.</summary>
public sealed class InicioDosJulgamentos(IPrazoDeRecursoRepository prazos, IReexamesDosRecursos reexames)
{
    /// <summary>
    /// Pelo identificador do julgamento: o prazo que termina por último entre os recursos que ele reúne e quantos documentos deles
    /// estão por reexaminar no instante informado. Os julgamentos precisam vir com os recursos.
    /// </summary>
    internal async Task<IReadOnlyDictionary<Guid, InicioDoJulgamento>> ListarAsync(
        IReadOnlyList<JulgamentoDeRecurso> julgamentos, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] decisoes = [.. julgamentos.SelectMany(static julgamento => julgamento.Recursos)
            .Select(static recurso => recurso.DecisaoRecorridaId)];
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> dasDecisoes = await prazos
            .ObterPrazosDasDecisoesAsync(decisoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> porConcluir = await reexames
            .ContarPorConcluirAsync(decisoes, instante, cancellationToken).ConfigureAwait(false);

        return julgamentos.ToDictionary(
            static julgamento => julgamento.Id, julgamento => julgamento.InicioCom(dasDecisoes, porConcluir));
    }
}
