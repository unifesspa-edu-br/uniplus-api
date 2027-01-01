namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class FormulariosDosRecursos
{
    /// <summary>Os formulários que as regras de recurso das fases e das etapas citam; a regra sem formulário não cita nenhum.</summary>
    public static IReadOnlySet<CodigoDoFormulario> Codigos(IEnumerable<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        return fases.Select(static fase => fase.RegraRecurso?.Parametros.FormularioCodigo)
            .Concat(etapas.SelectMany(static etapa => etapa.Recursos.Select(static recurso => recurso.Parametros.FormularioCodigo)))
            .OfType<CodigoDoFormulario>()
            .ToHashSet();
    }

    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
    [
        .. configuracao.Origem.NaOrdemDeOrigem("etapas", configuracao.Avaliacao.Etapas.Count)
            .SelectMany(i => DaEtapa(configuracao, cronograma, i)),
        .. configuracao.Origem.NaOrdemDeOrigem("fases", configuracao.Cronograma.CronogramaFases.Count)
            .SelectMany(i => DaFase(configuracao, cronograma, i)),
    ];

    /// <summary>Os formulários que algum recurso do processo manda preencher, sem o da regra que a leitura recusou.</summary>
    internal static IReadOnlySet<CodigoDoFormulario> Indicados(ConfiguracaoDeclarada configuracao) =>
        configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Recursos.Select(static recurso => recurso.Parametros.FormularioCodigo))
            .Concat(configuracao.Cronograma.CronogramaFases
                .Where((_, posicao) => !configuracao.Origem.TemParteRecusadaEm($"fases[{posicao}].regraRecurso"))
                .Select(static fase => fase.RegraRecurso?.Parametros.FormularioCodigo))
            .OfType<CodigoDoFormulario>()
            .ToHashSet();

    /// <summary>Algum recurso indica um formulário que o processo não tem e que a leitura não adotou: a conferência dele não foi feita.</summary>
    internal static bool AlgumCitaFormularioNaoLido(ConfiguracaoDeclarada configuracao) =>
        Indicados(configuracao).Any(codigo =>
            !configuracao.Coleta.FormulariosDeclarados.Any(formulario => formulario.Codigo == codigo)
            && configuracao.Origem.FormularioEnviadoSemAdocao(codigo.Valor));

    internal static IReadOnlyList<FaseOuEtapaCitada> FasesEEtapasQueImpedemConferirFormularios(ConfiguracaoDeclarada configuracao) =>
    [
        .. PendenciasDosProcedimentosDeRecurso.FasesEEtapasQueImpedemConferirProcedimentos(configuracao),
        .. EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem).EtapasComParteRecusadaEm("faseCodigo"),
    ];

    private static IEnumerable<FieldError> DaEtapa(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, int posicao)
    {
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas[posicao];
        string lista = $"etapas[{posicao}].recursos";
        FaseDeclarada? fase = etapa.FaseCodigo is { } codigo ? cronograma.FaseDeCodigo(codigo) : null;
        return configuracao.Origem.NaOrdemDeOrigem(lista, etapa.Recursos.Count)
            .SelectMany(i => DoRecurso(configuracao, cronograma, etapa.Recursos.ElementAt(i).Parametros.FormularioCodigo,
                fase?.Id, fase?.Citacao, $"{lista}[{i}].formularioCodigo"));
    }

    private static IEnumerable<FieldError> DaFase(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, int posicao)
    {
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases[posicao];
        string campo = $"fases[{posicao}].regraRecurso";
        return fase.RegraRecurso is { } recurso && !configuracao.Origem.TemParteRecusadaEm(campo)
            ? DoRecurso(configuracao, cronograma, recurso.Parametros.FormularioCodigo, fase.Id, cronograma.Fases[posicao].Citacao, $"{campo}.formularioCodigo")
            : [];
    }

    private static IEnumerable<FieldError> DoRecurso(
        ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma, CodigoDoFormulario? codigo,
        Guid? faseId, CitacaoDaFase? fase, string campo)
    {
        if (codigo is null)
        {
            return [Erro(campo, FormularioDoRecursoErrorCodes.NaoDeclarado, "Indique o formulário do processo que o candidato preenche para recorrer.")];
        }

        FormularioDeclarado[] formularios = [.. configuracao.Coleta.FormulariosDeclarados.Where(f => f.Codigo == codigo)];
        return formularios.Length == 0
            ? Ausente(configuracao, codigo, campo)
            : [.. formularios.SelectMany(f => Conferir(f, cronograma, faseId, fase, campo)).DistinctBy(e => e.Error.Code)];
    }

    // A recusa de inexistência só vale para o formulário que de fato não foi enviado: o que a leitura cortou por recusar a fase tem a causa dela.
    private static IEnumerable<FieldError> Ausente(ConfiguracaoDeclarada configuracao, CodigoDoFormulario codigo, string campo) =>
        configuracao.Origem.TemParteRecusadaEm("formularios") || configuracao.Origem.FormularioEnviadoSemAdocao(codigo.Valor) ? [] :
        [Erro(campo, FormularioDoRecursoErrorCodes.Inexistente, $"O formulário '{codigo}' não existe no processo. Crie o formulário ou indique outro.")];

    private static IEnumerable<FieldError> Conferir(
        FormularioDeclarado formulario, CronogramaDoProcesso cronograma, Guid? faseId, CitacaoDaFase? fase, string campo)
    {
        if (formulario.FaseId is { } id && faseId is { } recursoId && id != recursoId && !cronograma.FaseSemJulgar(id)
            && cronograma.Fases.FirstOrDefault(f => f.Id == id) is { } faseDoFormulario)
        {
            yield return Erro(campo, FormularioDoRecursoErrorCodes.DeOutraFase,
                $"O formulário '{formulario.Codigo}' está ligado à fase {faseDoFormulario.Citacao}, e o recurso é da fase {fase}. Ligue o formulário à fase do recurso ou indique outro.");
        }

        if (formulario.Obrigatorio)
        {
            yield return Erro(campo, FormularioDoRecursoErrorCodes.Obrigatorio,
                $"O formulário '{formulario.Codigo}' é obrigatório para todos os candidatos, mas só quem recorre o preenche. Marque-o como não obrigatório ou indique outro.");
        }
    }

    private static FieldError Erro(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
