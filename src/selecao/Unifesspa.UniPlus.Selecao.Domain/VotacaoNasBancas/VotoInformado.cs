namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>O voto como chega de quem vota, com os comprovantes dos envios que leu, antes de qualquer conferência.</summary>
/// <param name="Sentido">O código do sentido: favorável ou desfavorável à pessoa avaliada.</param>
/// <param name="Observacao">A observação do voto, obrigatória.</param>
/// <param name="Marcacoes">As respostas da lista de conferência.</param>
/// <param name="ComprovantesLidos">Os comprovantes dos envios que quem vota leu.</param>
/// <param name="EscolhaDaListaId">A escolha da lista de conferência que quem vota leu; nula quando não leu uma escolha.</param>
public sealed record VotoInformado(string? Sentido, string? Observacao, IReadOnlyList<MarcacaoInformada> Marcacoes,
    IReadOnlyList<Guid> ComprovantesLidos, Guid? EscolhaDaListaId)
{
    private SentidoDoMotivo? SentidoReconhecido =>
        CatalogoDe<SentidoDoMotivo>.TentarObter(Sentido, out SentidoDoMotivo valor) ? valor : null;

    /// <summary>As recusas do conteúdo do voto.</summary>
    /// <param name="chavesDeConferencia">
    /// Os itens da lista de conferência que se aplicam ao cadastro; nulo quando não puderam ser lidos, e então as marcações ficam
    /// sem conferir.
    /// </param>
    public IReadOnlyList<FieldError> Recusas(IReadOnlyList<string>? chavesDeConferencia) =>
    [
        .. DoSentido(),
        .. DaObservacao(ObservacaoDoVoto.De(Observacao)),
        .. chavesDeConferencia is null ? [] : ConferenciaDasMarcacoes.Conferir(Marcacoes, chavesDeConferencia),
    ];

    /// <summary>O voto conferido, pronto para cifrar, já com o identificador do registro que vai ser gravado.</summary>
    /// <exception cref="InvalidOperationException">O voto tem recusa.</exception>
    public VotoEmClaro EmClaro(IReadOnlyList<string> chavesDeConferencia)
    {
        ArgumentNullException.ThrowIfNull(chavesDeConferencia);
        if (Recusas(chavesDeConferencia).Count > 0)
        {
            throw new InvalidOperationException("O voto recusado não vira registro.");
        }

        Guid votoId = Guid.CreateVersion7();
        return new(
            new(votoId, SentidoReconhecido!.Value, ObservacaoDoVoto.De(Observacao).Valor),
            new(votoId, EscolhaDaListaId, ConferenciaDasMarcacoes.Conferidas(Marcacoes, chavesDeConferencia)),
            ComprovantesLidos);
    }

    public override string ToString() => nameof(VotoInformado);

    private IEnumerable<FieldError> DoSentido() =>
        SentidoReconhecido is null ? [new("sentido", VotacaoDaBancaErrors.SentidoInvalido())] : [];

    private static IEnumerable<FieldError> DaObservacao(ObservacaoDoVoto observacao) =>
        observacao.Recusas.Select(static recusa => new FieldError("observacao", recusa));
}
