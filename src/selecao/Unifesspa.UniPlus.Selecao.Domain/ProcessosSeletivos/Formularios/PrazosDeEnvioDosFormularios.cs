namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PrazosDeEnvioDosFormularios
{
    public static JanelaDeTempo Resolvido(FormularioProcesso formulario, CronogramaDoProcesso cronograma)
    {
        ArgumentNullException.ThrowIfNull(formulario);
        ArgumentNullException.ThrowIfNull(cronograma);
        return formulario.PrazoDeEnvioResolvido(Fase(formulario, cronograma)?.Janela ?? new JanelaDeTempo(null, null));
    }

    public static DomainError? RecusaDoEnvio(FormularioProcesso formulario, CronogramaDoProcesso cronograma, DateTimeOffset agora, TimeZoneInfo fuso)
    {
        return RecusaDoEnvio(Resolvido(formulario, cronograma), agora, fuso);
    }

    public static DomainError? RecusaDoEnvio(JanelaDeTempo prazo, DateTimeOffset agora, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentNullException.ThrowIfNull(fuso);
        string? mensagem = prazo.Completa ? MensagemDaPosicao(prazo, agora, fuso) : "O prazo de envio deste formulário ainda não está definido.";
        return mensagem is null ? null : new DomainError(FormularioProcessoErrorCodes.EnvioForaDoPrazo, mensagem);
    }

    /// <summary>
    /// Em que ponto está o prazo no instante dado. O início e o fim contam como abertos; o prazo sem um dos dois ainda não abriu.
    /// </summary>
    public static SituacaoDoPrazoDeEnvio Situacao(JanelaDeTempo prazo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        if (!prazo.Completa)
        {
            return SituacaoDoPrazoDeEnvio.NaoAberto;
        }

        return prazo.PosicaoDe(agora) switch
        {
            PosicaoNaJanela.Antes => SituacaoDoPrazoDeEnvio.NaoAberto,
            PosicaoNaJanela.Depois => SituacaoDoPrazoDeEnvio.Encerrado,
            _ => SituacaoDoPrazoDeEnvio.Aberto,
        };
    }

    private static string? MensagemDaPosicao(JanelaDeTempo prazo, DateTimeOffset agora, TimeZoneInfo fuso) => prazo.PosicaoDe(agora) switch
    {
        PosicaoNaJanela.Antes => $"O envio deste formulário começa em {FormatacaoDeInstante.Formatar(prazo.Inicio!.Value, fuso)}, no horário de {FusoInstitucional.Nome}.",
        PosicaoNaJanela.Depois => $"O envio deste formulário se encerrou em {FormatacaoDeInstante.Formatar(prazo.Fim!.Value, fuso)}, no horário de {FusoInstitucional.Nome}.",
        _ => null,
    };

    internal static IEnumerable<FieldError> Causas(ConfiguracaoDeclarada configuracao)
    {
        CronogramaDoProcesso cronograma = configuracao.CronogramaLido();
        FormularioProcesso[] formularios = [.. OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios)];
        return configuracao.Origem.NaOrdemDeOrigem("formularios", formularios.Length)
            .SelectMany(indice => CausasDoFormulario(formularios[indice], cronograma, indice)
                .Concat(CausasDaInscricao(formularios[indice], cronograma, indice)));
    }

    internal static (bool SemJulgar, IReadOnlyList<FaseOuEtapaCitada> Partes) FasesQueImpedemConferirPrazos(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma)
    {
        FormularioProcesso[] semJulgar = [.. configuracao.Coleta.Formularios.Where(formulario => formulario.PrazoDeEnvio is not null
            && (Fase(formulario, cronograma) is not { } fase || fase.Janela.Invertida))];
        IReadOnlyList<FaseOuEtapaCitada> partes = semJulgar.Any(formulario => cronograma.FaseSemJulgar(formulario.FaseId))
            ? cronograma.FasesRecusadasPelaLeitura : [];
        return (semJulgar.Length > 0, partes);
    }

    private static IEnumerable<FieldError> CausasDaInscricao(FormularioProcesso formulario, CronogramaDoProcesso cronograma, int indice)
    {
        if (formulario.PrazoDeEnvio is null || !formulario.Obrigatorio || Fase(formulario, cronograma)?.ColetaInscricao != true
            || cronograma.FaseQueAncoraOPeriodoDeInscricao?.Janela is not { Completa: true, Invertida: false } inscricao)
            return [];
        JanelaDeTempo prazo = Resolvido(formulario, cronograma);
        return prazo.Inicio > inscricao.Inicio || prazo.Fim < inscricao.Fim
            ? [Recusa(indice, prazo.Inicio > inscricao.Inicio ? "inicioDoEnvio" : "fimDoEnvio", FormularioProcessoErrorCodes.PrazoMenorQueInscricao,
                "O prazo de envio do formulário obrigatório da inscrição precisa abranger todo o período de inscrição.")]
            : [];
    }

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
