namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDasExigenciasDeFaseConcluida
{
    internal static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, ExigenciasNoDocumento? enviadas,
        ExigenciasDeclaradas daBase, AndamentoDasFases andamento)
    {
        IEnumerable<AlteracoesDoDocumento.Alteracao> mudancas = alteracoes.Itens.Where(static item =>
            item.Bloco == AlteracoesDoDocumento.PonteiroDasExigencias && item.Chave is not null);
        return [.. mudancas.GroupBy(static item => item.Chave!, StringComparer.Ordinal)
            .Where(grupo => FaseConcluida(grupo, enviadas, daBase, andamento))
            .Select(static grupo => new FieldError(grupo.First().Ponteiro, new DomainError(RetificacaoErrorCodes.FaseConcluidaAlterada,
                "A exigência de fase concluída não pode ser incluída, retirada nem alterada.")))];
    }

    private static bool FaseConcluida(IGrouping<string, AlteracoesDoDocumento.Alteracao> mudancas,
        ExigenciasNoDocumento? enviadas, ExigenciasDeclaradas daBase, AndamentoDasFases andamento)
    {
        bool incluida = mudancas.Any(static item => item.Tipo == TipoDaAlteracao.ParteIncluida);
        string? chaveDaFase = incluida ? enviadas?.Exigencias.FirstOrDefault(item => item.Chave == mudancas.Key)?.FaseChave : null;
        Guid? faseId = incluida ? null : daBase.DocumentosExigidos.FirstOrDefault(item => item.Chave.Valor == mudancas.Key)?.ExigidoNaFaseId;
        return andamento.FaseConcluida(faseId, chaveDaFase);
    }
}
