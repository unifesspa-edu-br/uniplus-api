namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using System.Collections.Frozen;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using ValueObjects;

public static class ApuracaoDasEliminacoes
{
    private static readonly FrozenDictionary<(string Codigo, string Versao), Func<ParametrosRegraEliminacao, AvaliacaoParaEliminacao, bool>> Funcoes =
        new Dictionary<(string, string), Func<ParametrosRegraEliminacao, AvaliacaoParaEliminacao, bool>>
        {
            { Chave(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, VersoesDasRegrasDoCatalogo.Primeira), Registrar<ParametrosEliminacaoPorCorteEmAreaDoEnem>(EliminacoesNasAreasDoEnem.Corte) },
            { Chave(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, VersoesDasRegrasDoCatalogo.Segunda), Registrar<ParametrosEliminacaoPorCorteEmAreaDoEnem>(EliminacoesNasAreasDoEnem.Corte) },
            { Chave(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, VersoesDasRegrasDoCatalogo.Primeira), Registrar<ParametrosEliminacaoPorZeroEmAreaDoEnem>(EliminacoesNasAreasDoEnem.Zero) },
            { Chave(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, VersoesDasRegrasDoCatalogo.Segunda), Registrar<ParametrosEliminacaoPorZeroEmAreaDoEnem>(EliminacoesNasAreasDoEnem.Zero) },
            { Chave(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem, VersoesDasRegrasDoCatalogo.Primeira), Registrar<ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem>(EliminacoesNasAreasDoEnem.Falta) },
            { Chave(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa, VersoesDasRegrasDoCatalogo.Primeira), Registrar<ParametrosEliminacaoPorNotaMinimaNaEtapa>(EliminacoesNaEtapa.NotaMinima) },
            { Chave(RegraDeEliminacaoPorCalculo.AusenciaNaEtapa, VersoesDasRegrasDoCatalogo.Primeira), Registrar<ParametrosEliminacaoPorAusenciaNaEtapa>(EliminacoesNaEtapa.Ausencia) },
        }.ToFrozenDictionary();

    public static bool Possui(string codigo, string versao) => Funcoes.ContainsKey((codigo, versao));

    public static IReadOnlyList<EliminacaoAtingida> Apurar(IReadOnlyList<RegraEliminacao> regras, AvaliacaoParaEliminacao avaliacao)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(avaliacao);
        List<EliminacaoAtingida> atingidas = [];
        for (int posicao = 0; posicao < regras.Count; posicao++)
        {
            RegraEliminacao regra = regras[posicao];
            if (FuncaoDe(regra)(regra.Parametros, avaliacao))
                atingidas.Add(new(posicao, regra.Regra, regra.Parametros));
        }
        return atingidas;
    }

    private static (string, string) Chave(RegraDeEliminacaoPorCalculo regra, string versao) => (regra.Codigo(), versao);

    private static Func<ParametrosRegraEliminacao, AvaliacaoParaEliminacao, bool> Registrar<TParametros>(Func<TParametros, AvaliacaoParaEliminacao, bool> funcao)
        where TParametros : ParametrosRegraEliminacao =>
        (parametros, avaliacao) => parametros is TParametros tipados
            ? funcao(tipados, avaliacao)
            : throw new InvalidOperationException("Os parâmetros não correspondem à regra de eliminação.");

    private static Func<ParametrosRegraEliminacao, AvaliacaoParaEliminacao, bool> FuncaoDe(RegraEliminacao regra) =>
        Funcoes.TryGetValue((regra.Regra.Codigo, regra.Regra.Versao), out Func<ParametrosRegraEliminacao, AvaliacaoParaEliminacao, bool>? funcao)
            ? funcao
            : throw new InvalidOperationException($"Não há função para a regra de eliminação {regra.Regra.Codigo}, versão {regra.Regra.Versao}.");
}
