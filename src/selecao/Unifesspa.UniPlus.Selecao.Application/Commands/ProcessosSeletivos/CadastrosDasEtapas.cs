namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// Os cadastros que a edição das etapas consulta. O tipo de banca, a regra do catálogo e a unidade são lidos uma vez
/// por chave: duas etapas que requerem a mesma banca, ou que abrem janela recursal sob a mesma regra, são
/// o caso comum, e cada releitura aconteceria com o <c>SELECT ... FOR UPDATE</c> do processo na mão.
/// </summary>
public sealed class CadastrosDasEtapas(
    ITipoEtapaReader tipoEtapaReader,
    ITipoBancaReader tipoBancaReader,
    IModalidadeReader modalidadeReader,
    IRegraCatalogoReader regraCatalogoReader,
    IDadoCandidatoReader dadoCandidatoReader,
    IResolvedorDaUnidadeResponsavel resolvedorDaUnidade)
{
    public ITipoEtapaReader TiposDeEtapa { get; } = tipoEtapaReader;

    /// <summary>As modalidades da convocação das bancas, lidas uma vez por gravação antes de declarar as bancas das etapas.</summary>
    internal ModalidadesDaConvocacaoLidas ModalidadesDaConvocacao { get; } = new(modalidadeReader);

    internal LeituraMemoizada<ProcessoSeletivo, ContextoDoCatalogo> Catalogos { get; } =
        new(async (processo, cancellationToken) => ContextoDoCatalogo.De(
            processo, await dadoCandidatoReader.ListarAsync(cancellationToken).ConfigureAwait(false),
            await DescricoesDasModalidades.LerAsync(modalidadeReader, cancellationToken).ConfigureAwait(false)));

    /// <summary>As unidades que cuidam das bancas das etapas, resolvidas no cadastro atual.</summary>
    internal LeituraMemoizada<Guid, UnidadeResponsavelSnapshot> Unidades { get; } =
        new((unidadeId, cancellationToken) => resolvedorDaUnidade.ResolverAsync(unidadeId, cancellationToken));

    internal LeituraMemoizada<Guid, TipoBancaView> TiposDeBanca { get; } =
        new((tipoBancaId, cancellationToken) => tipoBancaReader.ObterPorIdAsync(tipoBancaId, cancellationToken));

    internal LeituraMemoizada<(string Codigo, string Versao), RegraCatalogo> Regras { get; } =
        new((regra, cancellationToken) => regraCatalogoReader.ObterAsync(regra.Codigo, regra.Versao, cancellationToken));
}
