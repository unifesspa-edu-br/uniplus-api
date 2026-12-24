namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O parecer final conferido, em claro e cifrado.</summary>
public sealed record ParecerFinalPreparado(ParecerEmClaro EmClaro, ParecerCifrado Cifrado)
{
    public override string ToString() => nameof(ParecerFinalPreparado);
}

/// <summary>Um pedido de registro do parecer final, com o que já se leu fora da coleção dos votos.</summary>
/// <param name="NumeroDaVotacao">A votação de que a pessoa quer registrar o parecer.</param>
/// <param name="Informado">O parecer como foi enviado.</param>
/// <param name="Motivos">Os motivos que o edital da chamada dá à banca.</param>
/// <param name="RecusasDaSituacao">As recusas pela situação do cadastro.</param>
/// <param name="ComprovantesLidos">Os comprovantes dos envios que quem assina leu.</param>
/// <param name="Preparado">O parecer cifrado; nulo quando há recusa que impediu prepará-lo.</param>
/// <param name="Vigente">O parecer que vale; nulo quando o cadastro não tem um.</param>
public sealed record PedidoDeParecerFinal(
    int NumeroDaVotacao,
    ParecerFinalInformado Informado,
    IReadOnlyCollection<MotivoDoParecer> Motivos,
    IReadOnlyList<FieldError> RecusasDaSituacao,
    IReadOnlyList<Guid> ComprovantesLidos,
    ParecerFinalPreparado? Preparado,
    ParecerVigente? Vigente)
{
    internal bool RepeteOVigente => Preparado is { } novo && Vigente is { } vigente && vigente.Repete(novo.EmClaro, ComprovantesLidos);

    public override string ToString() => nameof(PedidoDeParecerFinal);
}
