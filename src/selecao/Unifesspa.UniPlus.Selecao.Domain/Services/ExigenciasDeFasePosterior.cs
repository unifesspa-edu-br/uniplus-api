namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using ValueObjects;

/// <summary>
/// As exigências que, na fase da inscrição ou na da etapa de uma banca, ainda não se decidem porque dependem de um dado que só
/// se conhece depois dela (UNI-REQ-0077, UNI-REQ-0147). Um exemplo, na inscrição, é a modalidade da convocação, que só
/// existe depois do resultado. A avaliação da comprovação as recebe como bloqueadas: não são exigidas nem
/// dispensadas.
/// </summary>
/// <remarks>
/// Na fase da inscrição se conhece o que os formulários das fases até ela perguntam, o que se deriva direta ou encadeadamente
/// desses dados e o que chega de fora como dado conhecido. O resto é de fase posterior: o campo de um
/// formulário de fase posterior, o grupo dele e o dado que o processo não pergunta nem deriva. Na etapa, só bloqueia o dado que a
/// versão situa em fase posterior à dela: o que ainda não tem valor por outra causa é resposta que falta, e a banca decide.
/// </remarks>
public static class ExigenciasDeFasePosterior
{
    /// <param name="dadosConhecidos">Os dados que a avaliação já recebe conhecidos, como os pressupostos.</param>
    public static ExigenciasQueAguardamDados Na(ConfiguracaoAvaliavel configuracao, IReadOnlyDictionary<string, DadoResolvido> dadosConhecidos)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(dadosConhecidos);

        if (FormulariosAteAInscricao(configuracao) is not { } formularios)
        {
            return ExigenciasQueAguardamDados.Nenhuma;
        }

        ConhecimentoAteAInscricao conhecimento = ConhecimentoAteAInscricao.De(configuracao, formularios, dadosConhecidos);

        return Bloqueadas(configuracao.RegrasAvaliadas, (documento, grupoRepetido) =>
            ParaTodas(!conhecimento.ConheceOGrupo(grupoRepetido) || documento.Condicoes.Any(c => !conhecimento.ConheceODado(c.Dado))));
    }

    /// <summary>
    /// As exigências que a etapa ainda não decide. A que os dados conhecidos já decidem não entra, ainda que cite dado de fase posterior.
    /// </summary>
    /// <param name="regras">As regras de comprovação da versão.</param>
    /// <param name="formulario">O formulário avaliado, com os dados da pessoa candidata e os de cada membro.</param>
    /// <param name="deFasePosterior">O que só se conhece depois da fase da etapa.</param>
    /// <param name="exigenciasSemVinculo">As exigências avaliadas sem o vínculo ativo de graduação.</param>
    internal static ExigenciasQueAguardamDados NaEtapa(RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario, DadosDeFasePosterior deFasePosterior,
        IReadOnlySet<Guid> exigenciasSemVinculo)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> ocorrencias = AvaliacaoDaInscricao.OcorrenciasVisiveis(formulario);

        return Bloqueadas(regras, (documento, grupoRepetido) =>
        {
            bool Aguarda(IReadOnlyDictionary<string, DadoResolvido> dados) => AguardaDadoPosterior(documento, dados, deFasePosterior, exigenciasSemVinculo);
            if (grupoRepetido is null) return ParaTodas(Aguarda(formulario.Dados));
            IReadOnlyList<OcorrenciaDoGrupo> membros = ocorrencias.GetValueOrDefault(grupoRepetido, []);
            return membros.Count == 0 ? ParaTodas(deFasePosterior.Grupo(grupoRepetido))
                : [.. membros.Where(m => Aguarda(m.ComOsDadosDaPessoa(formulario.Dados))).Select(static m => m.OcorrenciaId)];
        });
    }

    private static bool AguardaDadoPosterior(
        DocumentoExigido documento, IReadOnlyDictionary<string, DadoResolvido> dados, DadosDeFasePosterior deFasePosterior, IReadOnlySet<Guid> exigenciasSemVinculo)
    {
        IReadOnlyDictionary<string, DadoResolvido> dadosDaExigencia = ExigenciasDoVinculoAtivo.DadosDaExigencia(documento.Id, dados, exigenciasSemVinculo);
        return documento.AplicavelPara(dadosDaExigencia) == Ternario.Indeterminado
            && documento.Condicoes.Select(static condicao => condicao.Dado).Any(dado => SemValorAinda(dadosDaExigencia, dado) && deFasePosterior.Dado(dado));
    }

    private static bool SemValorAinda(IReadOnlyDictionary<string, DadoResolvido> dados, string dado) =>
        !dados.TryGetValue(dado, out DadoResolvido? resolvido) || resolvido.Estado == EstadoDado.Indeterminado;

    private static string?[] ParaTodas(bool aguarda) => aguarda ? [null] : [];

    private static ExigenciasQueAguardamDados Bloqueadas(RegrasDeComprovacaoDaVersao regras, Func<DocumentoExigido, string?, IEnumerable<string?>> bloqueada) =>
        ExigenciasQueAguardamDados.De([.. regras.RegrasSemGrupo.SelectMany(regra => Bloqueadas(regra, grupoRepetido: null, bloqueada))]);

    private static IEnumerable<(Guid, string?)> Bloqueadas(RegraDeComprovacao regra, string? grupoRepetido, Func<DocumentoExigido, string?, IEnumerable<string?>> bloqueada)
    {
        string? repetido = regra.GrupoDoFormularioParaRepeticao ?? grupoRepetido;
        if (regra.Forma != FormaDeComprovacao.Documento)
        {
            return regra.Itens.SelectMany(item => Bloqueadas(item, repetido, bloqueada));
        }

        return bloqueada(regra.DocumentoExigido!, repetido).Select(pessoa => (regra.DocumentoExigido!.Id, pessoa));
    }

    /// <summary>
    /// Os formulários que perguntam numa fase até a da inscrição, a mais tardia entre as dos formulários da inscrição;
    /// nulo quando o processo não tem formulário de inscrição com fase, e então não há fase da inscrição de que partir.
    /// </summary>
    private static List<CodigoDoFormulario>? FormulariosAteAInscricao(ConfiguracaoAvaliavel configuracao)
    {
        Dictionary<Guid, FaseCronograma> fasesPorId = configuracao.Fases.ToDictionary(static f => f.Id);
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(configuracao.Fases);
        if (FaseDaInscricao(configuracao, fasesPorId, ordem) is not { } faseDaInscricao)
        {
            return null;
        }

        return [.. configuracao.Formularios
            .Where(f => f.FaseId is { } fase && fasesPorId.TryGetValue(fase, out FaseCronograma? faseDoFormulario) && !ordem.Posterior(faseDoFormulario, faseDaInscricao))
            .Select(static f => f.Codigo)];
    }

    private static FaseCronograma? FaseDaInscricao(ConfiguracaoAvaliavel configuracao, Dictionary<Guid, FaseCronograma> fasesPorId, OrdemDoCronograma ordem) =>
        ordem.MaisTardia(configuracao.FormulariosQueServemAInscricao
            .Select(f => f.FaseId is { } faseId && fasesPorId.TryGetValue(faseId, out FaseCronograma? fase) ? fase : null));
}
