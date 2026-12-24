namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class FaseEfetivaDoDado
{
    /// <summary>
    /// A recusa de citar o dado numa condição de aplicação de exigência da fase dada (UNI-REQ-0144, UNI-REQ-0077):
    /// nenhum documento é pedido antes de o dado ser conhecido. O dado fica conhecido na mais
    /// tardia entre a fase do catálogo (<paramref name="pontoResolucaoPorDado"/>) e a fase do
    /// formulário que o produz; o derivado por regra, não antes das suas dependências; e o agregado
    /// sobre grupo repetível (<paramref name="membroPorAgregado"/>), não antes do dado de membro. O dado só é
    /// citado por documento cujo formulário alcança a resposta do formulário que o produz
    /// (<see cref="AlcanceDasRespostas"/>): a habilitação usa, de outro formulário, só dados dos obrigatórios respondidos antes.
    /// </summary>
    /// <remarks>
    /// Dado que o processo não coleta, não deriva e o catálogo não situa não é recusado aqui: a
    /// recusa por dado fora do processo é da conferência do universo. O derivado do sistema usa a
    /// fase do catálogo e a das dependências declaradas pelo mecanismo dele. O formulário que o processo não tem na fase da
    /// exigência também não é recusado aqui: a recusa que orienta é a da conferência das exigências do formulário.
    /// </remarks>
    public static DomainError? RecusaDeFaseDoGatilho(
        ConfiguracaoDeclarada configuracao,
        string dado,
        Guid exigidoNaFaseId,
        CodigoDoFormulario? formularioDaExigencia,
        IReadOnlyDictionary<string, string> pontoResolucaoPorDado,
        IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);
        ArgumentNullException.ThrowIfNull(pontoResolucaoPorDado);
        ArgumentNullException.ThrowIfNull(membroPorAgregado);

        if (PontoDaExigencia(configuracao, exigidoNaFaseId, formularioDaExigencia) is not { } ponto)
        {
            return null;
        }

        return RecusaDaFaseEfetiva(configuracao, dado, ponto.Fase, pontoResolucaoPorDado, membroPorAgregado)
            ?? RecusaDaRespostaNaoAlcancada(configuracao, dado, ponto, membroPorAgregado);
    }

    /// <summary>
    /// A fase da exigência e o formulário que a entrega, quando o processo tem o formulário nessa fase; sem formulário
    /// declarado, só a fase. Nulo quando a fase não pertence ao cronograma ou o formulário não está nela.
    /// </summary>
    private static PontoDeUso? PontoDaExigencia(ConfiguracaoDeclarada configuracao, Guid exigidoNaFaseId, CodigoDoFormulario? formularioDaExigencia)
    {
        if (configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == exigidoNaFaseId) is not { } faseDaExigencia)
        {
            return null;
        }

        if (formularioDaExigencia is null)
        {
            return new PontoDeUso(faseDaExigencia, null);
        }

        return configuracao.Coleta.FormulariosDeclarados.FirstOrDefault(formulario => formulario.Codigo == formularioDaExigencia && formulario.FaseId == exigidoNaFaseId) is { } formulario
            ? new PontoDeUso(faseDaExigencia, formulario)
            : null;
    }

    private static DomainError? RecusaDaFaseEfetiva(
        ConfiguracaoDeclarada configuracao,
        string dado,
        FaseCronograma faseDaExigencia,
        IReadOnlyDictionary<string, string> pontoResolucaoPorDado,
        IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(configuracao.Cronograma.CronogramaFases);
        FaseConhecida conhecida = FaseEmQueODadoFicaConhecido.Resolver(
            new OrigensDoDadoNaConfiguracaoDeclarada(configuracao, pontoResolucaoPorDado, membroPorAgregado), ordem, dado);

        return FaseEmQueODadoFicaConhecido.RecusaDeFasePosterior(dado, conhecida, faseDaExigencia, ordem);
    }

    private static DomainError? RecusaDaRespostaNaoAlcancada(
        ConfiguracaoDeclarada configuracao, string dado, PontoDeUso ponto, IReadOnlyDictionary<string, string> membroPorAgregado) =>
        RespostaNaoAlcancada(configuracao, dado, ponto, membroPorAgregado, [])
            ? new DomainError(
                DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado,
                $"O dado '{dado}' vem de um formulário cuja resposta o formulário que entrega o documento não alcança.")
            : null;

    /// <summary>
    /// Se o dado, diretamente ou por uma dependência, é coletado só por formulários que o ponto não alcança; o dado
    /// que nenhum formulário coleta não tem resposta a alcançar.
    /// </summary>
    private static bool RespostaNaoAlcancada(
        ConfiguracaoDeclarada configuracao, string dado, PontoDeUso ponto, IReadOnlyDictionary<string, string> membroPorAgregado, HashSet<string> emAvaliacao)
    {
        FormularioDeclarado[] produtores = [.. FormulariosQueColetam(configuracao, dado)];
        if (produtores.Length > 0)
        {
            return !produtores.Any(produtor => AlcanceDasRespostas.Alcanca(ponto, produtor, configuracao.Cronograma.CronogramaFases));
        }

        return emAvaliacao.Add(dado)
            && DependenciasDoDado(configuracao, dado, membroPorAgregado).Any(dependencia => RespostaNaoAlcancada(configuracao, dependencia, ponto, membroPorAgregado, emAvaliacao));
    }

    private static IEnumerable<FormularioDeclarado> FormulariosQueColetam(ConfiguracaoDeclarada configuracao, string dado) =>
        configuracao.Coleta.Campos
            .Where(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal))
            .Select(campo => configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == campo.FormularioId))
            .OfType<FormularioProcesso>()
            .Select(static formulario => formulario.Declarado);

    /// <summary>
    /// Os dados de que o valor do dado depende no processo: os citados pela regra de derivação dele,
    /// os declarados pelo mecanismo do derivado do sistema, ou o dado de membro, quando ele é
    /// agregado sobre grupo repetível.
    /// </summary>
    internal static IEnumerable<string> DependenciasDoDado(ConfiguracaoDeclarada configuracao, string dado, IReadOnlyDictionary<string, string> membroPorAgregado) =>
        DependenciasDoDado(
            dado,
            configuracao.DerivacoesEfetivas().FirstOrDefault(r => string.Equals(r.CodigoDado, dado, StringComparison.Ordinal))?.DadosCitados ?? [],
            membroPorAgregado.TryGetValue(dado, out string? membro) ? [membro] : []);

    /// <summary>Junta as três origens de dependência, na configuração declarada e na publicada.</summary>
    internal static IEnumerable<string> DependenciasDoDado(
        string dado, IEnumerable<string> citadosPelasDerivacoes, IEnumerable<string> dadosDeMembro) =>
        citadosPelasDerivacoes.Concat(DerivadosDoSistema.Dependencias.GetValueOrDefault(dado) ?? []).Concat(dadosDeMembro);
}
