namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a versão publicada declara para a classificação, igual para todas as pessoas candidatas.</summary>
public sealed record RegrasDaClassificacaoDoProcesso
{
    private RegrasDaClassificacaoDoProcesso(RegrasDaEscolhaDaEdicao escolha, VagasDeclaradas vagas, IReadOnlyList<CriterioDesempate> criteriosDesempate) =>
        (Escolha, Vagas, CriteriosDesempate) = (escolha, vagas, criteriosDesempate);

    public RegrasDaEscolhaDaEdicao Escolha { get; }
    public VagasDeclaradas Vagas { get; }
    public IReadOnlyList<CriterioDesempate> CriteriosDesempate { get; }

    /// <summary>Falso quando a ordem de alocação publicada não serve ao número de opções de curso: dá para conferir as inscrições, não para distribuir as vagas.</summary>
    internal bool PreencheTodasAsOpcoes { get; private init; }

    /// <summary>
    /// Os dados do candidato de que o cálculo depende, sem repetição: o que decide o direito ao Fator de Atenuação das
    /// Desigualdades de Acesso, quando o processo o aplica, e os que os critérios de desempate comparam.
    /// </summary>
    internal IReadOnlySet<string> DadosCitados() =>
        CriteriosDesempate.SelectMany(static criterio => criterio.Parametros.DadosCitados())
            .Concat(Escolha.Fada?.DadoElegibilidadeCodigo is { } doFator ? [doFator] : [])
            .ToHashSet(StringComparer.Ordinal);

    /// <exception cref="InvalidOperationException">
    /// A versão publicada não declara a classificação ou o preenchimento das vagas, ou cita regra sem cálculo.
    /// </exception>
    public static RegrasDaClassificacaoDoProcesso Da(AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(vagas);
        IReadOnlyList<RegraSemCalculo> semCalculo = RegrasDoCalculoDaClassificacao.SemCalculo(avaliacao, vagas);
        if (semCalculo.Count > 0)
            throw new InvalidOperationException($"Não há cálculo para o que a versão publicada declara: {string.Join("; ", semCalculo)}.");
        if (vagas.Preenchimento?.RegraDoMomento is null)
            throw new InvalidOperationException("A versão publicada não declara o preenchimento das vagas ou a regra do momento do remanejamento.");
        return new(EscolhaDe(avaliacao, vagas.Fada), vagas, avaliacao.CriteriosDesempate)
        {
            PreencheTodasAsOpcoes = RegrasDoCalculoDaClassificacao.PreencheTodasAsOpcoes(avaliacao.Classificacao!.RegraOrdemAlocacao, vagas.OpcoesDeCurso),
        };
    }

    private static RegrasDaEscolhaDaEdicao EscolhaDe(AvaliacaoDeclarada avaliacao, ConfiguracaoDoFada? fada) => new(
        RegrasDoCalculoDaClassificacao.EtapaDoEnem(avaliacao)!.Id,
        PrecisaoDaNotaDoEdital.Da(avaliacao.Classificacao) ?? throw new InvalidOperationException("A versão publicada não declara a precisão da nota final."),
        [.. avaliacao.Classificacao!.RegrasEliminacao],
        RegrasDoDesempate.AreasNaOrdemDoDesempate(RegrasDoDesempate.EmOrdem(avaliacao.CriteriosDesempate)),
        fada);
}
