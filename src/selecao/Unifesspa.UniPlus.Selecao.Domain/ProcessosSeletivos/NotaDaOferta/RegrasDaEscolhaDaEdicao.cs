namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que o processo declara para a escolha da edição do ENEM, igual para todas as pessoas candidatas.</summary>
public sealed record RegrasDaEscolhaDaEdicao
{
    /// <param name="fada">O Fator de Atenuação das Desigualdades de Acesso que o processo declara; nulo quando não o aplica.</param>
    /// <exception cref="InvalidOperationException">Não há cálculo para o que o processo declarou.</exception>
    public RegrasDaEscolhaDaEdicao(
        Guid etapaId, PrecisaoDaNotaDoEdital precisao, IReadOnlyList<RegraEliminacao> regras, IReadOnlyList<string> areasDeDesempateEmOrdem,
        ConfiguracaoDoFada? fada)
    {
        ArgumentNullException.ThrowIfNull(precisao);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(areasDeDesempateEmOrdem);
        (EtapaId, Precisao, Eliminacoes, AreasDeDesempateEmOrdem, Fada) = (etapaId, precisao, [.. regras], [.. areasDeDesempateEmOrdem], fada);
        if (!PossuiPara(Fada, Eliminacoes, EtapaId))
            throw new InvalidOperationException("Não há cálculo para a regra de nota mínima na etapa do ENEM em processo que aplica o Fator.");
    }

    public Guid EtapaId { get; }
    public PrecisaoDaNotaDoEdital Precisao { get; }
    public IReadOnlyList<RegraEliminacao> Eliminacoes { get; }
    public IReadOnlyList<string> AreasDeDesempateEmOrdem { get; }
    public ConfiguracaoDoFada? Fada { get; }

    /// <summary>
    /// Se há cálculo para as regras de eliminação do processo. Com o Fator, a nota mínima na própria etapa do ENEM não tem cálculo:
    /// nenhuma regra diz se ela compara a nota com ou sem o acréscimo.
    /// </summary>
    public static bool PossuiPara(ConfiguracaoDoFada? fada, IReadOnlyList<RegraEliminacao> regras, Guid etapaId)
    {
        ArgumentNullException.ThrowIfNull(regras);
        return fada is null ||
            !regras.Any(regra => regra.Parametros is ParametrosEliminacaoPorNotaMinimaNaEtapa minima && minima.EtapaId == etapaId);
    }
}
