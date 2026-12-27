namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
        if (!SubstituiQuemEstaCom(vigente, atuacao) && !SubstituiQuemAvaliou(vigente, atuacao)
            && (atuacao.Distribuicao.RecusaDaFormaAoAssumir() is not null || ReservaExigeAtribuicao(vigente, atuacao)))
        {
            yield return new(null, JulgamentoDeRecursoErrors.NaoPermiteAssumir());
        }
        if (IndisponivelParaAssumir(vigente, atuacao)) { yield return new(null, JulgamentoDeRecursoErrors.JaAtribuido()); }
        if (PessoaImpedida(atuacao, atuacao.NaVotacao.Pessoa)) { yield return new(null, JulgamentoDeRecursoErrors.ExigeOutroAvaliador()); }
    }

    /// <summary>As recusas que dependem de quem está com o recurso e da pessoa escolhida.</summary>
    /// <param name="vigente">A atribuição que vale, ou nula quando o recurso está livre.</param>
    /// <param name="vistaId">A atribuição que quem pede viu, ou nula quando viu o recurso livre.</param>
    /// <param name="destino">A designação escolhida, ou nula quando ela não foi informada ou não é da banca.</param>
    internal static IEnumerable<FieldError> DeAtribuir(AtribuicaoDoJulgamento? vigente, Guid? vistaId, DesignacaoNaBanca? destino, AtuacaoNoJulgamento atuacao)
    {
        if (vigente?.Id != vistaId) { yield return new(null, JulgamentoDeRecursoErrors.AtribuicaoMudou()); }
        if (destino is not null && vigente?.DesignacaoId == destino.Id)
        {
            yield return new("designacaoId", JulgamentoDeRecursoErrors.JaComAPessoaEscolhida());
        }
        if (destino is not null && RedesignacaoProibida(vigente, destino, atuacao))
        {
            yield return new(null, JulgamentoDeRecursoErrors.RedesignacaoNaoPermitida());
        }
        if (destino is not null && PessoaImpedida(atuacao, destino.Pessoa))
        {
            yield return new(null, JulgamentoDeRecursoErrors.ExigeOutroAvaliador());
        }
    }

    private static bool IndisponivelParaAssumir(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao)
    {
        if (vigente is not null) { return !SubstituiQuemEstaCom(vigente, atuacao); }
        return atuacao.Reserva?.Situacao switch
        {
            SituacaoDaReservaDoRecurso.Reservado => atuacao.Reserva.Designacao?.Id != atuacao.DesignacaoDeQuemAtuaId,
            _ => false,
        };
    }

    private static bool ReservaExigeAtribuicao(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao) =>
        vigente is null && atuacao.Reserva?.Situacao is SituacaoDaReservaDoRecurso.ReservadoSemPessoaApta or SituacaoDaReservaDoRecurso.SoPorDesignacao;

    private static bool SubstituiQuemAvaliou(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao) =>
        vigente is null && atuacao.Reserva is { PorSubstituicao: true, Designacao.Id: var id } && id == atuacao.DesignacaoDeQuemAtuaId;

    internal static bool SubstituiQuemEstaCom(AtribuicaoDoJulgamento? vigente, AtuacaoNoJulgamento atuacao) =>
        vigente is not null && atuacao.DesignacaoDeQuemAtuaId is { } designacao && designacao != vigente.DesignacaoId
        && atuacao.NaVotacao.Lugares.DesignacaoQueRespondePor(vigente.DesignacaoId)?.Id == designacao;

    private static bool RedesignacaoProibida(AtribuicaoDoJulgamento? vigente, DesignacaoNaBanca destino, AtuacaoNoJulgamento atuacao)
    {
        if (atuacao.PresidenciaPodeRedesignarRecurso != false) { return false; }
        if (vigente is not null) { return (atuacao.NaVotacao.Lugares.DesignacaoQueRespondePor(vigente.DesignacaoId)?.Id ?? vigente.DesignacaoId) != destino.Id; }
        return atuacao.Reserva?.Situacao switch
        {
            SituacaoDaReservaDoRecurso.Reservado => atuacao.Reserva.Designacao?.Id != destino.Id,
            SituacaoDaReservaDoRecurso.ReservadoSemPessoaApta => true,
            _ => false,
        };
    }

    private static bool PessoaImpedida(AtuacaoNoJulgamento atuacao, PessoaDaBanca pessoa) =>
        atuacao.Criterio == CriterioDeAtribuicaoDoRecurso.SomenteOutroAvaliador
            && (!atuacao.QuemAvaliou.EhConhecido || atuacao.QuemAvaliou.Inclui(pessoa));
}
