namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

internal static class RecusasDaRegraNaApuracao
{
    internal static Result<Guid?> Conferir(HomologacaoResolvida homologacao)
    {
        ArgumentNullException.ThrowIfNull(homologacao);
        EtapaProcesso[] etapas = [.. homologacao.Configuracao.Configuracao.Avaliacao.Etapas.Where(static etapa => etapa.DeclaraNotaDoEnem)];
        List<FieldError> recusas = [.. Enquadramentos(homologacao), .. CondicoesDoInepSemEtapa(homologacao, etapas.Length)];
        return recusas.Count > 0 ? Result<Guid?>.ValidationFailure(recusas)
            : Result<Guid?>.Success(homologacao.Regra.TemConfirmacaoDoInep ? etapas[0].Id : null);
    }

    // O sistema ainda não avalia o enquadramento sobre a inscrição enviada.
    private static IEnumerable<FieldError> Enquadramentos(HomologacaoResolvida homologacao) =>
        homologacao.Regra.Alternativas.SelectMany((alternativa, indice) => alternativa.Condicoes
            .Select((condicao, posicao) => (condicao, indice, posicao)))
            .Where(static item => item.condicao.Enquadramento is not null)
            .Select(item => NaCondicao(homologacao, item.indice, item.posicao, "enquadramento", new DomainError(
                HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado,
                $"A condição {item.posicao + 1} da alternativa {item.indice + 1} da fase {homologacao.Fase.Citacao} tem enquadramento, que ainda não é apurado sobre a inscrição. Retire o enquadramento da condição.")));

    private static IEnumerable<FieldError> CondicoesDoInepSemEtapa(HomologacaoResolvida homologacao, int quantidadeDeEtapas) =>
        quantidadeDeEtapas == 1 ? [] : homologacao.Regra.Alternativas.SelectMany((alternativa, indice) => alternativa.Condicoes
            .Select((condicao, posicao) => (condicao, indice, posicao)))
            .Where(static item => item.condicao.Tipo == TipoDeCondicaoDeHomologacao.ResultadoNoRetornoDoInep)
            .Select(item => NaCondicao(homologacao, item.indice, item.posicao, "tipo", new DomainError(
                HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem,
                $"A condição {item.posicao + 1} da alternativa {item.indice + 1} da fase {homologacao.Fase.Citacao} exige exatamente uma etapa com a nota do ENEM para a apuração. Ajuste as etapas ou retire a condição.")));

    private static FieldError NaCondicao(HomologacaoResolvida homologacao, int alternativa, int condicao, string campo, DomainError erro) =>
        new($"fases[{homologacao.PosicaoDaFase}].regraDeHomologacao.alternativas[{alternativa}].condicoes[{condicao}].{campo}", erro);
}
