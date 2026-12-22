namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O início e o fim do prazo da manifestação de interesse de uma chamada, os dois inclusivos, em UTC e em
/// microssegundos, a precisão do banco. O fuso institucional só formata as mensagens.
/// </summary>
public sealed record PeriodoDaManifestacao
{
    private const string CampoDoInicio = "inicio";
    private const string CampoDoFim = "fim";

    private PeriodoDaManifestacao(DateTimeOffset inicio, DateTimeOffset fim) => (Inicio, Fim) = (inicio, fim);

    public DateTimeOffset Inicio { get; }

    public DateTimeOffset Fim { get; }

    /// <summary>Cria o período com as datas informadas.</summary>
    /// <returns>Falha com todas as recusas das datas: a que falta e o fim que não é posterior ao início.</returns>
    public static Result<PeriodoDaManifestacao> Criar(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        if (inicio is not { } comeca || fim is not { } termina)
        {
            return Result<PeriodoDaManifestacao>.ValidationFailure([.. RecusasDeDataAusente(inicio, fim)]);
        }

        PeriodoDaManifestacao periodo = new(NaPrecisaoDoBanco(comeca), NaPrecisaoDoBanco(termina));
        return periodo.Fim > periodo.Inicio
            ? Result<PeriodoDaManifestacao>.Success(periodo)
            : Result<PeriodoDaManifestacao>.ValidationFailure([FimNaoPosterior()]);
    }

    /// <summary>Remonta o período de um prazo já gravado.</summary>
    internal static PeriodoDaManifestacao Reidratar(DateTimeOffset inicio, DateTimeOffset fim) => new(inicio, fim);

    public SituacaoDoPrazoDaManifestacao SituacaoEm(DateTimeOffset instante) =>
        instante < Inicio ? SituacaoDoPrazoDaManifestacao.AindaNaoAberto
        : instante > Fim ? SituacaoDoPrazoDaManifestacao.Encerrado
        : SituacaoDoPrazoDaManifestacao.Aberto;

    /// <summary>
    /// Confere a alteração deste prazo, o que está valendo: antes de começar, muda-se livremente; depois, aberto ou
    /// encerrado, o início não muda e o fim só se adia. Cada data informada é conferida mesmo que a outra falte.
    /// </summary>
    public IEnumerable<FieldError> RecusasDaAlteracao(
        DateTimeOffset? novoInicio, DateTimeOffset? novoFim, DateTimeOffset agora, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(fuso);

        return SituacaoEm(agora) == SituacaoDoPrazoDaManifestacao.AindaNaoAberto
            ? []
            : RecusasDepoisDoInicio(novoInicio, novoFim, fuso);
    }

    private IEnumerable<FieldError> RecusasDepoisDoInicio(DateTimeOffset? novoInicio, DateTimeOffset? novoFim, TimeZoneInfo fuso)
    {
        if (novoInicio is { } inicio && NaPrecisaoDoBanco(inicio) != Inicio)
        {
            yield return SoPodeSerAdiado(CampoDoInicio, "a data de início não pode mais mudar. Mantenha o início", fuso);
        }

        if (novoFim is { } fim && NaPrecisaoDoBanco(fim) < Fim)
        {
            yield return SoPodeSerAdiado(CampoDoFim, "a data-limite só pode ser adiada. Informe um fim igual ou posterior ao atual", fuso);
        }
    }

    private FieldError SoPodeSerAdiado(string campo, string orientacao, TimeZoneInfo fuso) => new(campo, new DomainError(
        ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado,
        $"O prazo da manifestação de interesse desta chamada começou em {FormatacaoDeInstante.Formatar(Inicio, fuso)}, e {orientacao}. A data-limite atual é {FormatacaoDeInstante.Formatar(Fim, fuso)}, no horário de {FusoInstitucional.Nome}."));

    private static IEnumerable<FieldError> RecusasDeDataAusente(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        if (inicio is null)
        {
            yield return Ausente(CampoDoInicio, "Informe a data e a hora em que começa o prazo da manifestação de interesse.");
        }

        if (fim is null)
        {
            yield return Ausente(CampoDoFim, "Informe a data e a hora em que termina o prazo da manifestação de interesse.");
        }
    }

    private static FieldError Ausente(string campo, string mensagem) =>
        new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem));

    private static FieldError FimNaoPosterior() => new(CampoDoFim, new DomainError(
        ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior,
        "O fim do prazo da manifestação de interesse precisa ser posterior ao início. Corrija uma das duas datas."));

    private static DateTimeOffset NaPrecisaoDoBanco(DateTimeOffset instante) =>
        instante.ToUniversalTime().TruncadoEmMicrossegundos();
}
