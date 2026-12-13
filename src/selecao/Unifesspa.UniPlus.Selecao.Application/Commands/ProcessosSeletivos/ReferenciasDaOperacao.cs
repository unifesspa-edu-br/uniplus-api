namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Services;

using Unifesspa.UniPlus.Publicacoes.Contracts;

internal readonly record struct ReferenciasDaOperacao(
    InstanteDoComando Instante,
    TipoAtoPublicadoView? TipoDoAto,
    IReadOnlyList<Guid> AtosDaLinhagem,
    PeriodoDeInscricaoResolvido? Periodo)
{
    internal static ReferenciasDaOperacao DoEnvio(AtoEDocumentoConferidos ato, PeriodoDeInscricaoResolvido? periodo) =>
        new(ato.Publicacao, ato.TipoDoAto, ato.AtosDaLinhagem, periodo);

    internal static ReferenciasDaOperacao DaAnalise(
        InstanteDoComando instante, TipoAtoPublicadoView? tipoDoAto, IReadOnlyList<Guid> atosDaLinhagem, PeriodoDeInscricaoResolvido? periodo) =>
        new(instante, tipoDoAto, atosDaLinhagem, periodo);
}
