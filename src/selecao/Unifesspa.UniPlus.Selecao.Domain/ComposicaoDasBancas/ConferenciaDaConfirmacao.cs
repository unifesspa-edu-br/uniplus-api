namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// O que a confirmação sabe, fora da composição, para conferir as linhas em montagem: a composição que a banca declara, as
/// linhas com inscrição enviada no processo e as titularidades das pessoas nas outras bancas. O que não foi lido não é
/// conferido.
/// </summary>
internal sealed record FatosDaConfirmacao(ComposicaoDeclarada? Declarada, IReadOnlySet<Guid> ImpedidasPorInscricao,
    AtuacaoEmBancaParalela.ContextoDosTitulares? Titulares);

/// <summary>
/// A sequência das conferências da confirmação sobre a composição: primeiro as linhas, depois o conjunto contra o declarado e,
/// por fim, as pessoas, cada família na ordem de inclusão das linhas. Cada conferência acumula a sua recusa.
/// </summary>
internal static class ConferenciaDaConfirmacao
{
    internal static List<FieldError> Erros(DesignacoesDaBanca designacoes, FatosDaConfirmacao fatos, DateTimeOffset instante)
    {
        IReadOnlyList<DesignacaoNaBanca> montagem = designacoes.EmMontagem;
        List<FieldError> erros = [];
        if (montagem.Count == 0) { erros.Add(new(null, ComposicaoDaBancaErrors.SemDesignacaoEmMontagem())); }
        erros.AddRange(montagem.Where(static linha => linha.PortariaId is null)
            .Select(static _ => new FieldError(null, PortariaErrors.DesignacaoSemPortaria())));
        if (fatos.Declarada is { } declarada) { erros.AddRange(ConferenciaDaComposicaoDeclarada.Erros(declarada, designacoes.Conjunto(instante), montagem, instante)); }
        erros.AddRange(ImpedidasPorInscricao(montagem, fatos));
        erros.AddRange(TitularesEmParalela(montagem, fatos.Titulares));
        return erros;
    }

    private static IEnumerable<FieldError> ImpedidasPorInscricao(IReadOnlyList<DesignacaoNaBanca> montagem, FatosDaConfirmacao fatos) =>
        montagem.Where(linha => fatos.ImpedidasPorInscricao.Contains(linha.Id))
            .Select(_ => new FieldError(null, ComposicaoDaBancaErrors.ImpedidaPorInscricaoNoProcesso()));

    private static IEnumerable<FieldError> TitularesEmParalela(IReadOnlyList<DesignacaoNaBanca> montagem,
        AtuacaoEmBancaParalela.ContextoDosTitulares? titulares)
    {
        if (titulares is null) { return []; }
        List<string> bancas = [.. montagem.Where(linha => linha.Titularidade == TitularidadeNaBanca.Titular)
            .SelectMany(linha => AtuacaoEmBancaParalela.BancasDaTitular(titulares, linha.Pessoa, linha.VigenteDe, linha.VigenteAte))
            .Distinct(StringComparer.Ordinal)];
        return bancas.Count == 0 ? [] : [new FieldError(null, ComposicaoDaBancaErrors.TitularEmBancaParalela(bancas))];
    }
}
