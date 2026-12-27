namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que impede assumir o recurso ou passá-lo a alguém onde uma só pessoa decide, e agir nele quem não está com ele.
/// </summary>
internal static class RecusasDaAtribuicaoDoRecurso
{
    /// <summary>Se o recurso está com quem faz o pedido. Sem atribuição ou sem designação em exercício, não está.</summary>
    internal static bool EstaCom(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao) =>
        vigente is not null && vigente.DesignacaoId == atuacao.DesignacaoDeQuemAtuaId;

    /// <summary>A recusa de propor, devolver e decidir de quem não está com o recurso; a banca que vota não o entrega a ninguém.</summary>
    internal static IEnumerable<FieldError> DeQuemNaoEstaCom(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao)
    {
        if (atuacao.UmaSoPessoaDecide && !EstaCom(vigente, atuacao)) { yield return new(null, JulgamentoDeRecursoErrors.NaoEstaComVoce()); }
    }

    /// <summary>As recusas que dependem da forma de atribuição da banca e de quem já está com o recurso.</summary>
    internal static IEnumerable<FieldError> DeAssumir(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao)
    {
        if (SubstituiQuemEstaCom(vigente, atuacao)) { yield break; }
        if (atuacao.Distribuicao.RecusaDaFormaAoAssumir() is not null) { yield return new(null, JulgamentoDeRecursoErrors.NaoPermiteAssumir()); }
        if (vigente is not null) { yield return new(null, JulgamentoDeRecursoErrors.JaAtribuido()); }
    }

    internal static bool SubstituiQuemEstaCom(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao) =>
        vigente is not null && atuacao.DesignacaoDeQuemAtuaId is { } designacaoId && vigente.DesignacaoId != designacaoId
        && atuacao.NaVotacao.Lugares.DesignacaoQueRespondePor(vigente.DesignacaoId)?.Id == designacaoId;

    /// <summary>As recusas que dependem de quem está com o recurso e da pessoa escolhida.</summary>
    /// <param name="vigente">A atribuição que vale, ou nula quando o recurso está livre.</param>
    /// <param name="vistaId">A atribuição que quem pede viu, ou nula quando viu o recurso livre.</param>
    /// <param name="destino">A designação escolhida, ou nula quando ela não foi informada ou não é da banca.</param>
    internal static IEnumerable<FieldError> DeAtribuir(AtribuicaoDoJulgamento? vigente, Guid? vistaId, DesignacaoNaBanca? destino)
    {
        if (vigente?.Id != vistaId) { yield return new(null, JulgamentoDeRecursoErrors.AtribuicaoMudou()); }
        if (destino is not null && vigente?.DesignacaoId == destino.Id)
        {
            yield return new("designacaoId", JulgamentoDeRecursoErrors.JaComAPessoaEscolhida());
        }
    }
}
