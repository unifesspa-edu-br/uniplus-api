namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O que a conclusão do reexame recusaria agora, antes de olhar as decisões.</summary>
internal static class ImpedimentosDoReexame
{
    internal static IReadOnlyList<ImpedimentoDoParecerDto> De(ReexameLido lido)
    {
        Guid[] pendentes = [.. lido.PorItem()
            .Where(static par => par.Value.Situacao == SituacaoDoDocumentoNoReexame.Pendente).Select(static par => par.Key)];
        if (pendentes.Length == 0)
        {
            return [SemPendente(lido)];
        }

        DomainError semAcesso = ParecerDaBancaErrors.ItemSemAcesso();

        return [.. pendentes.Intersect(lido.ItensSemAcesso())
            .Select(item => new ImpedimentoDoParecerDto(semAcesso.Code, semAcesso.Message, item))];
    }

    private static ImpedimentoDoParecerDto SemPendente(ReexameLido lido)
    {
        DomainError recusa = lido.TemPendencia
            ? ReexameDoRecursoErrors.ArquivoEmVerificacao()
            : ReexameDoRecursoErrors.JaConcluido();

        return new(recusa.Code, recusa.Message);
    }
}
