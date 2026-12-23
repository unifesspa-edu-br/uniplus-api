namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A designação pela qual uma pessoa avalia os cadastros da banca.</summary>
public interface IDesignacoesDeQuemAvaliaRepository
{
    /// <summary>
    /// Bloqueia, até o fim da transação, as designações da pessoa na banca: dois pedidos da mesma pessoa contam os cadastros dela um
    /// depois do outro, e o limite não é ultrapassado.
    /// </summary>
    Task TravarDaPessoaAsync(Guid bancaId, PessoaDaBanca pessoa, CancellationToken cancellationToken);

    /// <summary>
    /// Bloqueia, até o fim da transação, a designação que for da banca: os pedidos que lhe dão cadastros contam um depois do outro, e o
    /// limite não é ultrapassado.
    /// </summary>
    Task TravarAsync(Guid designacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>A designação, em exercício ou não, ou nula quando ela não existe ou é de outra banca.</summary>
    Task<DesignacaoNaBanca?> ObterDaBancaAsync(Guid designacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>A designação da pessoa em exercício na banca no instante, ou nula quando ela não está em exercício.</summary>
    Task<DesignacaoNaBanca?> ObterEmExercicioAsync(Guid bancaId, PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken);
}
