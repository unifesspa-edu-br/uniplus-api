namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Resolve as derivações do pedido contra o vocabulário de dados do candidato e a oferta do processo, acumulando as
/// recusas (ADR-0125) de todas as derivações: primeiro as de forma, depois as de semântica e por fim as de coerência com o domínio do dado, cada grupo na ordem
/// do pedido, com o campo precedido da posição da derivação. A derivação recusada não esconde a recusa de outra.
/// </summary>
internal static class ResolucaoDasDerivacoes
{
    public static (List<DerivacaoNaPosicao> Resolvidas, List<FieldError> Recusas, List<string?> CodigosAceitos) Resolver(
        ProcessoSeletivo processo,
        IReadOnlyList<ConfiguracaoDerivacaoInput> entradas,
        ContextoDoCatalogo contexto)
    {
        IReadOnlySet<string> universo = DadosDisponiveis(processo, entradas);
        List<ResolucaoDaDerivacao> resolucoes =
            [.. entradas.Select(entrada => DerivacaoInformada.De(entrada).Resolver(contexto, universo))];
        List<FieldError> recusas = [.. RecusasPorGrupo(resolucoes, static (erro, i) => erro.NoCaminhoDe($"configuracoes[{i}]"))];

        return ([.. resolucoes.Select((r, i) => (Posicao: i, r.Configuracao))
            .Where(static r => r.Configuracao is not null)
            .Select(static r => new DerivacaoNaPosicao(r.Posicao, r.Configuracao!))], recusas, [.. resolucoes.Select(static r => r.DadoAlvoAceito)]);
    }

    // Os dados disponíveis na configuração final: os coletados pelo processo, os derivados definidos neste mesmo
    // pedido (a substituição é integral) e os que a oferta supre quando o processo não configura nenhum — a modalidade,
    // a opção pelas cotas e o egresso pela regra do sistema. Uma condição só pode citar um dado deste universo,
    // coerente com a recusa de dado citado inexistente da publicação.
    private static HashSet<string> DadosDisponiveis(ProcessoSeletivo processo, IReadOnlyList<ConfiguracaoDerivacaoInput> entradas)
    {
        HashSet<string> universo = new(
            DerivacoesDaOferta.Efetivas([], processo.DistribuicaoVagas).Select(static d => d.CodigoDado), StringComparer.Ordinal);
        universo.UnionWith(processo.DadosColetados.Select(static f => f.DadoCodigo));
        universo.UnionWith(entradas.Select(static e => e.CodigoDado).OfType<string>());

        return universo;
    }

    /// <summary>
    /// As recusas de forma, depois as de semântica e depois as de coerência, cada grupo na ordem das derivações;
    /// <paramref name="naPosicao"/> diz como cada recusa se localiza na derivação de índice dado.
    /// </summary>
    public static IEnumerable<FieldError> RecusasPorGrupo(
        IReadOnlyList<ResolucaoDaDerivacao> resolucoes, Func<FieldError, int, FieldError> naPosicao) =>
        NaPosicao(resolucoes, static r => r.RecusasDeForma, naPosicao)
            .Concat(NaPosicao(resolucoes, static r => r.RecusasDeSemantica, naPosicao))
            .Concat(NaPosicao(resolucoes, static r => r.RecusasDeCoerencia, naPosicao));

    private static IEnumerable<FieldError> NaPosicao(
        IReadOnlyList<ResolucaoDaDerivacao> resolucoes,
        Func<ResolucaoDaDerivacao, IReadOnlyList<FieldError>> recusasDoGrupo,
        Func<FieldError, int, FieldError> naPosicao) =>
        resolucoes.SelectMany((resolucao, i) => recusasDoGrupo(resolucao).Select(erro => naPosicao(erro, i)));
}

internal sealed record DerivacaoNaPosicao(int Posicao, ConfiguracaoDerivacaoDado Configuracao)
{
    public VinculosDoCampo VinculosNoCampo() => new($"configuracoes[{Posicao}]",
        VinculosDeDados.De([Configuracao.CodigoDado],
            Configuracao.Regras.SelectMany(static r => r.Condicoes).Select(static c => (c.Dado, c.Valor)),
            Configuracao.CodigosContribuidos));
}
