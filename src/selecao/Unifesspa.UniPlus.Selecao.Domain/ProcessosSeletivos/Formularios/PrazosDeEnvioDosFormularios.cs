namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PrazosDeEnvioDosFormularios
{
    public static JanelaDeTempo Resolvido(FormularioProcesso formulario, CronogramaDoProcesso cronograma)
    {
        ArgumentNullException.ThrowIfNull(formulario);
        ArgumentNullException.ThrowIfNull(cronograma);
        return formulario.PrazoDeEnvioResolvido(Fase(formulario, cronograma)?.Janela ?? new JanelaDeTempo(null, null));
    }

    internal static IEnumerable<FieldError> Causas(ConfiguracaoDeclarada configuracao)
    {
        CronogramaDoProcesso cronograma = configuracao.CronogramaLido();
        FormularioProcesso[] formularios = [.. OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios)];
        return configuracao.Origem.NaOrdemDeOrigem("formularios", formularios.Length)
            .SelectMany(indice => CausasDoFormulario(formularios[indice], cronograma, indice));
    }

    internal static bool ComFaseSemJulgar(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        configuracao.Coleta.Formularios.Any(formulario => formulario.PrazoDeEnvio is not null
            && (Fase(formulario, cronograma) is not { } fase || fase.Janela.Invertida));

    private static FaseDeclarada? Fase(FormularioProcesso formulario, CronogramaDoProcesso cronograma) =>
        cronograma.Fases.FirstOrDefault(fase => fase.Id == formulario.FaseId);

    private static IEnumerable<FieldError> CausasDoFormulario(FormularioProcesso formulario, CronogramaDoProcesso cronograma, int indice) =>
        Fase(formulario, cronograma) is { Janela.Invertida: false } fase
            ? Conferir(formulario, fase.Janela, indice)
            : [];

    private static IEnumerable<FieldError> Conferir(FormularioProcesso formulario, JanelaDeTempo fase, int indice)
    {
        if (formulario.PrazoDeEnvio?.Inicio < fase.Inicio)
            yield return Recusa(indice, "inicioDoEnvio", FormularioProcessoErrorCodes.PrazoDeEnvioComecaAntesDaFase,
                $"O prazo de envio do formulário '{formulario.Codigo.Valor}' começa antes do início da fase: o prazo do formulário fica dentro do período da fase.");
        if (formulario.PrazoDeEnvio?.Fim > fase.Fim)
            yield return Recusa(indice, "fimDoEnvio", FormularioProcessoErrorCodes.PrazoDeEnvioTerminaDepoisDaFase,
                $"O prazo de envio do formulário '{formulario.Codigo.Valor}' termina depois do fim da fase: o prazo do formulário fica dentro do período da fase.");
        if (formulario.PrazoDeEnvioResolvido(fase).Invertida)
            yield return Recusa(indice, formulario.PrazoDeEnvio?.Fim is null ? "inicioDoEnvio" : "fimDoEnvio", FormularioProcessoErrorCodes.PrazoDeEnvioComecaDepoisDoFim,
                $"O prazo de envio do formulário '{formulario.Codigo.Valor}' começa depois de terminar. Quando o formulário não declara o início ou o fim, vale o da fase.");
    }

    private static FieldError Recusa(int indice, string campo, string codigo, string mensagem) =>
        new($"formularios[{indice}].{campo}", new DomainError(codigo, mensagem));
}
