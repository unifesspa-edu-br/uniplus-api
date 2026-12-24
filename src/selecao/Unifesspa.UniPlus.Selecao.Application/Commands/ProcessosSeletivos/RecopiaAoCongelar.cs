namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.ProcessosSeletivos.ProvaPresencial;
using Domain.ProcessosSeletivos.Publicacao;
using Domain.ValueObjects;

using Kernel.Results;

using Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>A proteção do processo que a canonicalização congela e os dados que as versões publicadas já coletaram.</summary>
internal sealed record RecopiadoAoCongelar(ProtecaoVigenteDoProcesso Protecao, DadosDasVersoesPublicadas? Publicadas, IReadOnlyList<FieldError> RecusasDosFormatos);

/// <summary>
/// O que a publicação e a retificação fazem antes de canonicalizar: o catálogo é
/// editável depois que o item copiou dele a origem dos valores, o formato e a proteção, a unidade
/// responsável das fases pode ter mudado no cadastro e o tipo de documento pode ter sido reclassificado, e
/// os gates avaliam a cópia. Tudo é conferido antes e a recusa sai num só lote (ADR-0125); só então o
/// agregado refaz as cópias.
/// </summary>
public sealed class RecopiaAoCongelar(
    IResolvedorDaUnidadeResponsavel unidadeResponsavelResolvedor, LeituraDasVersoesPublicadas versoesPublicadas, IModalidadeReader modalidadeReader)
{
    /// <returns>
    /// A proteção do processo que a canonicalização congela e os dados já coletados que a origem informa; ou a
    /// recusa da leitura das versões publicadas, que precede as recusas de itens e unidades, somadas num lote.
    /// </returns>
    internal async Task<Result<RecopiadoAoCongelar>> RecopiarAsync(
        ProcessoSeletivo processo, CatalogoVivo catalogo, OrigemDoCongelamento origem, MunicipiosConferidosNoGeo municipios, CancellationToken cancellationToken)
    {
        Result<DadosDasVersoesPublicadas?> publicadas = await origem
            .DadosJaPublicadosAsync(versoesPublicadas, processo, cancellationToken)
            .ConfigureAwait(false);
        if (publicadas.IsFailure)
        {
            return Result<RecopiadoAoCongelar>.Failure(publicadas.Error!);
        }

        Result<RecopiadoAoCongelar> recopia = await RecopiarCopiasEUnidadesAsync(
            processo, catalogo, origem, municipios, origem.DeclaracaoConferida(processo), publicadas.Value, cancellationToken)
            .ConfigureAwait(false);
        return recopia.IsFailure
            ? Result<RecopiadoAoCongelar>.ValidationFailure(recopia.Errors)
            : recopia;
    }

    private async Task<Result<RecopiadoAoCongelar>> RecopiarCopiasEUnidadesAsync(
        ProcessoSeletivo processo,
        CatalogoVivo catalogo,
        OrigemDoCongelamento origem,
        MunicipiosConferidosNoGeo municipios,
        ConfiguracaoDeclarada conferida,
        DadosDasVersoesPublicadas? publicadas, CancellationToken cancellationToken)
    {
        ListasVaziasJaGravadas listas = origem.ListasVaziasJaGravadas();
        Result<CopiasConferidas> copias = ReconferenciaDosItensAoCongelar.Conferir(processo, catalogo, publicadas?.DadosJaColetados, conferida, listas);
        CopiasVivas vivas = await LerCopiasVivasAsync(processo, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> padroes = PadroesDasExigenciasQueLeemOCadastro(processo, catalogo.TiposVivos, origem.CongeladoNaVersaoVigente);
        IReadOnlyList<FieldError> formatos = ConferenciaDosFormatosHerdados.Conferir(conferida.Exigencias.DocumentosExigidos, padroes, origem.OrigemDasCausas(conferida));
        FieldError[] condicoes = ReconferenciaDasCondicoesDosItensDasBancas.Conferir(processo, ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, catalogo, listas));
        FieldError[] publico = ConferirPublico(processo, catalogo, conferida, listas);
        if (copias.IsFailure || vivas.Recusado || condicoes.Length > 0 || publico.Length > 0)
            return Result<RecopiadoAoCongelar>.ValidationFailure([.. copias.Errors, .. vivas.Recusas, .. condicoes, .. publico, .. formatos]);
        ProtecaoVigenteDoProcesso protecao = ProtecaoVigenteDasExigenciasDoProcesso.Montar(processo, catalogo.TiposVivos, catalogo.Dados, origem.CongeladoNaVersaoVigente);
        Result recopia = Recopiar(processo, copias.Value!, vivas, protecao, municipios, padroes);
        return recopia.IsFailure ? Result<RecopiadoAoCongelar>.ValidationFailure([.. recopia.Errors, .. formatos])
            : Result<RecopiadoAoCongelar>.Success(new(protecao, publicadas, formatos));
    }

    private static FieldError[] ConferirPublico(ProcessoSeletivo processo, CatalogoVivo catalogo, ConfiguracaoDeclarada conferida, ListasVaziasJaGravadas listas)
    {
        ContextoDoCatalogo contexto = ReconferenciaDasCondicoesDosItensDasBancas.Catalogo(processo, catalogo, listas);
        return [.. conferida.Avaliacao.Etapas.SelectMany((etapa, indice) => etapa.CondicaoDoPublico is not { } predicado
            ? [] : PredicadoDnfValidador.ConferirCondicoes(predicado, contexto.Vocabulario, null, contexto.DominiosDinamicos, listas)
                .Where(recusa => contexto.Vocabulario.ContainsKey(predicado.Clausulas[recusa.Clausula].Condicoes[recusa.Condicao].Dado))
                .Select(recusa => recusa.NoPredicado.NoCaminhoDoItem($"etapas[{indice}].condicaoDoPublico")))];
    }

    private async Task<CopiasVivas> LerCopiasVivasAsync(ProcessoSeletivo processo, CancellationToken cancellationToken) => new(
        await ReconferenciaDasUnidadesDasFases.ConferirAsync(processo, unidadeResponsavelResolvedor, cancellationToken).ConfigureAwait(false),
        await ReconferenciaDasModalidadesDasBancas.ConferirAsync(processo, modalidadeReader, cancellationToken).ConfigureAwait(false));

    // A exigência mantida conserva os formatos e o tamanho publicados: sem padrão, nada é relido nem conferido para ela.
    private static Dictionary<Guid, PadraoDeArquivoDoTipo> PadroesDasExigenciasQueLeemOCadastro(
        ProcessoSeletivo processo, IReadOnlyDictionary<Guid, TipoDocumentoView> tipos, CongeladoNaVersaoVigente? daVersaoVigente) =>
        processo.DocumentosExigidos
            .Where(exigencia => daVersaoVigente?.ExigenciaMantida(exigencia) is null && tipos.ContainsKey(exigencia.TipoDocumentoOrigemId))
            .ToDictionary(static exigencia => exigencia.Id, exigencia => CopiaDosCadastrosDasVagas.PadraoDeArquivo(tipos[exigencia.TipoDocumentoOrigemId]));

    private static Result Recopiar(
        ProcessoSeletivo processo, CopiasConferidas copias, CopiasVivas vivas, ProtecaoVigenteDoProcesso protecao, MunicipiosConferidosNoGeo municipios,
        IReadOnlyDictionary<Guid, PadraoDeArquivoDoTipo> padroes) =>
        processo.RecopiarAoCongelar(new CopiasDoCongelamento(
            copias.Copias, copias.DadosJaColetados, vivas.Unidades.Value!, protecao.Exigencias, municipios, padroes, copias.ConjuntoBasico)
        { ModalidadesVivas = vivas.Modalidades.Value! });

    /// <summary>As cópias vivas das unidades das fases e das etapas, e das modalidades das bancas, lidas do cadastro, ou as recusas de cada uma.</summary>
    private sealed record CopiasVivas(
        Result<IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot>> Unidades, Result<IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada>> Modalidades)
    {
        internal bool Recusado => Unidades.IsFailure || Modalidades.IsFailure;

        internal IEnumerable<FieldError> Recusas => [.. Unidades.Errors, .. Modalidades.Errors];
    }
}
