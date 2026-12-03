namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;


using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using ValueObjects;

/// <summary>
/// As exigências que, na fase da inscrição, ainda não se decidem porque dependem de um dado que só se
/// conhece depois dela (UNI-REQ-0077, UNI-REQ-0147). Um exemplo é a modalidade da convocação, que só
/// existe depois do resultado. A avaliação da comprovação as recebe como bloqueadas: não são exigidas nem
/// dispensadas.
/// </summary>
/// <remarks>
/// Na fase da inscrição se conhece o que os formulários das fases até ela perguntam, o que se deriva direta ou encadeadamente
/// desses dados e o que chega de fora como dado conhecido. O resto é de fase posterior: o campo de um
/// formulário de fase posterior, o grupo dele e o dado que o processo não pergunta nem deriva.
/// </remarks>
public static class ExigenciasDeFasePosterior
{
    /// <param name="dadosConhecidos">Os dados que a avaliação já recebe conhecidos, como os pressupostos.</param>
    public static IReadOnlySet<Guid> Na(ConfiguracaoAvaliavel configuracao, IReadOnlyDictionary<string, DadoResolvido> dadosConhecidos)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(dadosConhecidos);

        if (FormulariosAteAInscricao(configuracao) is not { } formularios)
        {
            return new HashSet<Guid>();
        }

        ConhecimentoAteAInscricao conhecimento = ConhecimentoAteAInscricao.De(configuracao, formularios, dadosConhecidos);

        return configuracao.RegrasDeComprovacao.RegrasSemGrupo.SelectMany(regra => Bloqueadas(regra, grupoRepetido: null, conhecimento)).ToHashSet();
    }

    // Uma exigência depende da fase posterior se seu grupo ou condição ainda não são conhecidos.
    private static IEnumerable<Guid> Bloqueadas(RegraDeComprovacao regra, string? grupoRepetido, ConhecimentoAteAInscricao conhecimento)
    {
        string? repetido = regra.GrupoDoFormularioParaRepeticao ?? grupoRepetido;
        if (regra.Forma != FormaDeComprovacao.Documento)
        {
            return regra.Itens.SelectMany(item => Bloqueadas(item, repetido, conhecimento));
        }

        DocumentoExigido documento = regra.DocumentoExigido!;
        bool bloqueada = !conhecimento.ConheceOGrupo(repetido) || documento.Condicoes.Any(c => !conhecimento.ConheceODado(c.Dado));

        return bloqueada ? [documento.Id] : [];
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
