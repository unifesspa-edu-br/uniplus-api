namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;

internal static class ConferenciaDosFatosAoCongelar
{
    /// <summary>
    /// Reconfere os dados contra o catálogo vivo e congela o metadado dos que as condições citam.
    /// O catálogo pode reclassificar a origem de um dado depois que ele virou dado coletado, e um
    /// vínculo morto congelado numa versão append-only seria irreparável. Os dados dos gatilhos
    /// continuam no processo e conhecidos até a fase de cada exigência, e o dado de cada critério de desempate
    /// continua no processo, porque itens, formulários e derivações mudam depois que a exigência ou o critério
    /// os citou.
    /// </summary>
    /// <remarks>Pressupõe os dados coletados coletáveis: quem chama confere a coletabilidade antes.</remarks>
    /// <returns>
    /// O metadado congelado dos dados citados em condição ou, com o metadado recusado, só a recusa dele; com o metadado
    /// resolvido, as causas dos gatilhos, a pendência do grupo, a recusa do dado do desempate e a do dado de elegibilidade, nessa ordem.
    /// </returns>
    internal static Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?> Conferir(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo, CadastrosDaConfiguracao cadastros)
    {
        Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?> metadados =
            ResolvedorMetadadosFatosCongelados.Resolver(processo, catalogoPorCodigo);
        if (metadados.IsFailure)
        {
            return metadados;
        }

        IReadOnlyList<FieldError> causas = CausasDosDados(processo, catalogoPorCodigo, cadastros);

        return causas.Count == 0 ? metadados : Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?>.ValidationFailure(causas);
    }

    private static IReadOnlyList<FieldError> CausasDosDados(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo, CadastrosDaConfiguracao cadastros) =>
        [
            .. ConferenciaDosFatosDosGatilhos.Conferir(processo, catalogoPorCodigo, cadastros),
            .. Desempate(processo, catalogoPorCodigo),
            .. Elegibilidade(processo, catalogoPorCodigo),
        ];

    private static IReadOnlyList<FieldError> Desempate(ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo) =>
        ConferenciaDoDadoDoDesempate.Conferir(processo, catalogoPorCodigo);

    private static IEnumerable<FieldError> Elegibilidade(ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo) =>
        ConferenciaDoFatoDeElegibilidade.Conferir(processo, catalogoPorCodigo) is { } recusa ? [new FieldError(null, recusa)] : [];
}
