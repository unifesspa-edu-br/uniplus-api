namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ImpedimentoDaSubstituta(IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem)
{
    internal async Task<IReadOnlyList<FieldError>> ConferirAsync(Guid processoId, Guid bancaId,
        PessoaDaBanca substituta, CancellationToken cancellationToken)
    {
        IReadOnlyList<JulgamentoDeRecurso> encaminhados = await julgamentos.ListarEncaminhadosABancaAsync(
            processoId, bancaId, cancellationToken).ConfigureAwait(false);
        List<JulgamentoDeRecurso> pendentes = [.. encaminhados.Where(static julgamento => julgamento.Decisao is null)];
        return pendentes.Count > 0 && await montagem.PessoaImpedidaAsync(pendentes, substituta, cancellationToken).ConfigureAwait(false)
            ? [new(null, ComposicaoDaBancaErrors.SubstituicaoNaoPermitida())] : [];
    }
}
