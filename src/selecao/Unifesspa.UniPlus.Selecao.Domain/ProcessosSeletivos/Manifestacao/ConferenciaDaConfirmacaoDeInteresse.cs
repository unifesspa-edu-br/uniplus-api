namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Confere se o candidato pode confirmar o interesse no instante do pedido. Com prazo registrado, decidem a convocação,
/// que vem primeiro, e as datas dele: a retificação que retira a manifestação não derruba o prazo que a chamada já tem. Sem
/// prazo, a recusa diz se o processo não prevê a manifestação ou se o prazo ainda não foi definido.
/// </summary>
/// <remarks>
/// Quem chama procura antes a confirmação já gravada: quem confirmou recebe o comprovante mesmo depois do fim do prazo.
/// </remarks>
public static class ConferenciaDaConfirmacaoDeInteresse
{
    /// <param name="declaracao">O que a configuração vigente prevê; só importa quando não há prazo.</param>
    /// <param name="prazo">O prazo da chamada pedida, ou nulo quando ela não o tem.</param>
    /// <param name="impedidaPelaConvocacao">Se a inscrição já foi convocada e o prazo não vale para quem foi.</param>
    /// <param name="agora">O instante do pedido.</param>
    /// <param name="fuso">O fuso em que as datas do prazo aparecem na recusa.</param>
    /// <returns>O prazo em que a confirmação vale, ou a recusa.</returns>
    public static Result<PrazoDaManifestacaoDeInteresse> Conferir(
        ManifestacaoDeInteresse? declaracao, PrazoDaManifestacaoDeInteresse? prazo, bool impedidaPelaConvocacao,
        DateTimeOffset agora, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(fuso);

        if (prazo is null)
        {
            return Result<PrazoDaManifestacaoDeInteresse>.Failure(declaracao is null ? NaoPrevista() : PrazoNaoDefinido());
        }

        // Vem antes do período: a recusa de prazo encerrado diria ao convocado que ele perdeu um direito.
        return impedidaPelaConvocacao
            ? Result<PrazoDaManifestacaoDeInteresse>.Failure(JaConvocada())
            : ConferirPeriodo(prazo, agora, fuso);
    }

    private static Result<PrazoDaManifestacaoDeInteresse> ConferirPeriodo(
        PrazoDaManifestacaoDeInteresse prazo, DateTimeOffset agora, TimeZoneInfo fuso) =>
        prazo.Periodo.PosicaoDe(agora) switch
        {
            PosicaoNaJanela.Antes => Result<PrazoDaManifestacaoDeInteresse>.Failure(AindaNaoAberto(prazo.Periodo, fuso)),
            PosicaoNaJanela.Depois => Result<PrazoDaManifestacaoDeInteresse>.Failure(Encerrado(prazo.Periodo, fuso)),
            _ => Result<PrazoDaManifestacaoDeInteresse>.Success(prazo),
        };

    private static DomainError JaConvocada() => new(
        ManifestacaoDeInteresseErrorCodes.InscricaoJaConvocada,
        "Você já foi convocado neste processo seletivo e não precisa confirmar o interesse. Acompanhe a sua convocação.");

    private static DomainError NaoPrevista() => new(
        ManifestacaoDeInteresseErrorCodes.NaoPrevista,
        "Este processo seletivo não prevê manifestação de interesse. Você não precisa confirmar nada.");

    private static DomainError PrazoNaoDefinido() => new(
        ManifestacaoDeInteresseErrorCodes.PrazoNaoDefinido,
        "O prazo para confirmar o interesse ainda não foi definido. Acompanhe as publicações do processo seletivo e volte quando o prazo for divulgado.");

    private static DomainError AindaNaoAberto(PeriodoDaManifestacao periodo, TimeZoneInfo fuso) => new(
        ManifestacaoDeInteresseErrorCodes.PrazoAindaNaoAberto,
        $"O prazo para confirmar o interesse começa em {FormatacaoDeInstante.Formatar(periodo.Inicio, fuso)} e vai até {FormatacaoDeInstante.Formatar(periodo.Fim, fuso)}, no horário de {FusoInstitucional.Nome}. Volte dentro desse prazo para confirmar.");

    private static DomainError Encerrado(PeriodoDaManifestacao periodo, TimeZoneInfo fuso) => new(
        ManifestacaoDeInteresseErrorCodes.PrazoEncerrado,
        $"O prazo para confirmar o interesse terminou em {FormatacaoDeInstante.Formatar(periodo.Fim, fuso)}, no horário de {FusoInstitucional.Nome}. Quem não confirmou dentro do prazo perde o direito de concorrer às vagas remanescentes. Consulte no edital do processo seletivo as regras de recurso.");
}
