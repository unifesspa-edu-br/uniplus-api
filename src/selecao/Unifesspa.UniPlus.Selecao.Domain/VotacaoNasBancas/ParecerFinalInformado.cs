namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O parecer final de uma votação como chega de quem conduz a banca, antes de qualquer conferência. O sentido não vem: é o que a
/// votação apurou.
/// </summary>
/// <param name="MotivoId">O motivo da decisão, entre os do edital.</param>
/// <param name="Fundamentacao">O texto que a pessoa avaliada recebe como fundamento da decisão.</param>
/// <param name="ItensDoEdital">Os itens do edital citados; nula ou vazia quando nenhum é citado.</param>
public sealed record ParecerFinalInformado(Guid? MotivoId, string? Fundamentacao, IReadOnlyList<string?>? ItensDoEdital)
{
    private const string CampoDosItens = "itensDoEdital";

    /// <summary>As recusas que não dependem do sentido apurado: a fundamentação, os itens do edital e o motivo.</summary>
    /// <param name="motivosDoEdital">Os motivos que o edital da chamada dá à banca.</param>
    public IReadOnlyList<FieldError> Recusas(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital)
    {
        ArgumentNullException.ThrowIfNull(motivosDoEdital);
        return
        [
            .. DaFundamentacao(TextoDoParecer.DaExplicacao(Fundamentacao)),
            .. ConferirItens().Errors,
            .. DoMotivo(motivosDoEdital),
        ];
    }

    /// <summary>
    /// O que o sentido apurado não admite: os itens do edital no resultado favorável e o motivo que é do edital, mas tem o sentido
    /// contrário.
    /// </summary>
    /// <param name="motivosDoEdital">Os motivos que o edital da chamada dá à banca.</param>
    /// <param name="apurado">O sentido que a votação apurou.</param>
    public IReadOnlyList<FieldError> RecusasPeloSentido(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital, SentidoDoMotivo apurado)
    {
        ArgumentNullException.ThrowIfNull(motivosDoEdital);
        return [.. DosItensPeloSentido(apurado), .. DoMotivoPeloSentido(motivosDoEdital, apurado)];
    }

    /// <summary>
    /// O parecer conferido, pronto para cifrar, já com o identificador do registro que vai ser gravado. Não decide documento nem tem
    /// marcação.
    /// </summary>
    /// <exception cref="InvalidOperationException">O parecer tem recusa.</exception>
    public ParecerEmClaro EmClaro(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital, SentidoDoMotivo apurado)
    {
        if (Recusas(motivosDoEdital).Count > 0 || RecusasPeloSentido(motivosDoEdital, apurado).Count > 0)
        {
            throw new InvalidOperationException("O parecer recusado não vira registro.");
        }

        Guid parecerId = Guid.CreateVersion7();
        ConteudoDoParecer conteudo = new(
            parecerId, apurado == SentidoDoMotivo.Favoravel, MotivoId, TextoDoParecer.DaExplicacao(Fundamentacao).Valor)
        {
            ItensDoEdital = ConferirItens().Value!.Itens,
        };
        return new(conteudo, [], new(parecerId, EscolhaDaListaId: null, []));
    }

    public override string ToString() => nameof(ParecerFinalInformado);

    private Result<ItensDoEditalDescumpridos> ConferirItens() => ItensDoEditalDescumpridos.Criar(ItensDoEdital, CampoDosItens);

    private IEnumerable<FieldError> DosItensPeloSentido(SentidoDoMotivo apurado) =>
        apurado == SentidoDoMotivo.Favoravel && ItensDoEdital is { Count: > 0 }
            ? [new(CampoDosItens, ParecerDaBancaErrors.ItensDoEditalNaoAdmitidos())]
            : [];

    private IEnumerable<FieldError> DoMotivoPeloSentido(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital, SentidoDoMotivo apurado) =>
        EstaNoEdital(motivosDoEdital) && !motivosDoEdital.Contains(new(MotivoId!.Value, apurado))
            ? [new("motivoId", ParecerDaBancaErrors.MotivoInvalido())]
            : [];

    private static IEnumerable<FieldError> DaFundamentacao(TextoDoParecer fundamentacao) =>
        fundamentacao.Informado
            ? fundamentacao.Recusas.Select(static recusa => new FieldError("fundamentacao", recusa))
            : [new("fundamentacao", ParecerDaBancaErrors.FundamentacaoNaoInformada())];

    private IEnumerable<FieldError> DoMotivo(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital)
    {
        if (MotivoId is null)
        {
            return [new("motivoId", ParecerDaBancaErrors.MotivoDaDecisaoNaoInformado())];
        }

        return EstaNoEdital(motivosDoEdital) ? [] : [new("motivoId", ParecerDaBancaErrors.MotivoInvalido())];
    }

    private bool EstaNoEdital(IReadOnlyCollection<MotivoDoParecer> motivosDoEdital) =>
        motivosDoEdital.Any(motivo => motivo.Id == MotivoId);
}
