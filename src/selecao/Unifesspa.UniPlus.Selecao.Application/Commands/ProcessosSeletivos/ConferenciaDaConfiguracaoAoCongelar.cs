namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Domain.ProcessosSeletivos.Edicao;
using Domain.ProcessosSeletivos.FasesEEtapas;
using Domain.ProcessosSeletivos.ProvaPresencial;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// A configuração conferida, pronta para ser canonicalizada: a configuração apta a congelar, a entrada do
/// canonicalizador e os cadastros com que ela foi julgada.
/// </summary>
internal sealed record ConfiguracaoConferida(
    EntradaCanonicalizacao Entrada, ConfiguracaoAptaACongelar ConfiguracaoApta, CadastrosDaConfiguracao Cadastros);

/// <summary>O que a conferência leu dos cadastros vivos, uma vez, para julgar a configuração e canonicalizá-la.</summary>
internal sealed record LeiturasDoCongelamento(
    CatalogoVivo Catalogo,
    RecopiadoAoCongelar Recopiado,
    TimeZoneInfo Fuso,
    CadastrosDaConfiguracao Cadastros,
    IReadOnlyList<FieldError> CausasDaAprovacao);

/// <summary>O catálogo vivo, a recópia feita ao congelar e as causas da aprovação da proteção, lidos antes da configuração.</summary>
internal sealed record CatalogoERecopia(CatalogoVivo Catalogo, RecopiadoAoCongelar Recopiado, IReadOnlyList<FieldError> CausasDaAprovacao, MunicipiosConferidosNoGeo MunicipiosDoGeo);

/// <summary>
/// Confere a configuração que a publicação e a retificação de ato único congelam, numa ordem só
/// de recusa (ADR-0109 D5, ADR-0125): lê os cadastros, confere a aprovação da proteção, confere a configuração
/// (<see cref="ConfiguracaoAptaACongelar"/>) e confere o que só a operação sabe. A recusa dos cadastros impede julgar a
/// configuração, mas não os anexos, o período e as condições disponíveis da retificação; a aprovação da proteção é regra sobre uma leitura que nunca falha, então
/// roda junto das demais, e a resposta traz as causas de todas: a aprovação, a configuração e a operação, nessa ordem. Nada é canonicalizado nem gravado enquanto houver causa. O que difere entre as operações vem da
/// <see cref="OrigemDoCongelamento"/>.
/// </summary>
public sealed class ConferenciaDaConfiguracaoAoCongelar(
    ConferenciaDoCatalogoEDaProtecao catalogos,
    RecopiaAoCongelar recopia,
    ConferenciaDosMunicipiosNoGeo municipios,
    IResolvedorFusoInstitucional resolvedorFuso,
    LeituraDosCadastrosDaConfiguracao cadastros,
    ConferenciaDaOperacaoAoCongelar operacao)
{
    /// <summary>
    /// As causas que saem daqui apontam o documento da configuração pelo ponteiro JSON (<see cref="PonteiroNoDocumento"/>), convertido
    /// num lugar só, ao montar o resultado. A causa do pedido de publicação ou de retificação (os anexos do edital) não é do documento
    /// e chega com o campo do pedido em notação de pontos, como em <c>anexos[0].documentoId</c>. A causa que não aponta campo
    /// (o ato, o cadastro) chega sem campo.
    /// </summary>
    internal async Task<Result<ConfiguracaoConferida>> ConferirAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        CancellationToken cancellationToken)
    {
        Result<(TimeZoneInfo Fuso, Result<CatalogoERecopia> Vivo)> leitura = await LerOFusoEOCatalogoAsync(processo, origem, cancellationToken).ConfigureAwait(false);
        if (leitura.IsFailure)
        {
            return Result<ConfiguracaoConferida>.ValidationFailure(leitura.Errors);
        }

        Result<LeiturasDoCongelamento> lidos = await ConcluirLeituraAsync(processo, ReferenciasDaOperacao.DoEnvio(ato, null), origem, leitura.Value.Fuso, leitura.Value.Vivo, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure)
        {
            return await RecusarPelosCadastrosAsync(processo, edital, ato, origem, lidos.Errors, cancellationToken).ConfigureAwait(false);
        }

        return await ConferirComOsCadastrosAsync(processo, edital, ato, origem, lidos.Value!, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<Result<DocumentoDaConfiguracaoConferido>> ConferirODocumentoAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem, IReadOnlyList<FieldError> causasDoPedido, CancellationToken cancellationToken)
    {
        Result<(TimeZoneInfo Fuso, Result<CatalogoERecopia> Vivo)> leitura = await LerOFusoEOCatalogoAsync(processo, origem, cancellationToken).ConfigureAwait(false);
        if (leitura.IsFailure)
        {
            return Result<DocumentoDaConfiguracaoConferido>.ValidationFailure(leitura.Errors);
        }
        Result<LeiturasDoCongelamento> lidos = await ConcluirLeituraAsync(processo, referencias, origem, leitura.Value.Fuso, leitura.Value.Vivo, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? await RecusarDocumentoPelosCadastrosAsync(processo, referencias, origem, lidos.Errors, causasDoPedido, cancellationToken).ConfigureAwait(false)
            : await ConferirDocumentoComCadastrosAsync(processo, referencias, origem, lidos.Value!, causasDoPedido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DocumentoDaConfiguracaoConferido>> ConferirDocumentoComCadastrosAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos, IReadOnlyList<FieldError> causasDoPedido, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoAptaACongelar> apta = ConfiguracaoAptaACongelar.Conferir(processo.Id, origem.DeclaracaoConferida(processo), lidos.Cadastros);
        ConferenciaDoDocumento documento = await operacao.ConferirODocumentoAsync(processo, referencias, origem, lidos, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> causas = NaOrdemDaResposta(
            [.. lidos.CausasDaAprovacao, .. lidos.Recopiado.RecusasDosFormatos, .. apta.Errors, .. documento.Documento.Causas],
            causasDoPedido, documento.Dados.Causas, documento.Condicoes, origem.DeclaracaoConferida(processo), origem);
        return causas.Count > 0
            ? Result<DocumentoDaConfiguracaoConferido>.ValidationFailure(causas)
            : Result<DocumentoDaConfiguracaoConferido>.Success(new(apta.Value!, documento, lidos));
    }

    private async Task<Result<DocumentoDaConfiguracaoConferido>> RecusarDocumentoPelosCadastrosAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem,
        IReadOnlyList<FieldError> causas, IReadOnlyList<FieldError> causasDoPedido, CancellationToken cancellationToken)
    {
        CondicoesConferidas conferidas = await operacao.ConferirAsCondicoesAsync(processo, referencias.Instante, origem, cancellationToken).ConfigureAwait(false);
        return Result<DocumentoDaConfiguracaoConferido>.ValidationFailure(
            NaOrdemDaResposta(causas, causasDoPedido, [], conferidas, origem.DeclaracaoConferida(processo), origem));
    }

    private async Task<Result<ConfiguracaoConferida>> ConferirComOsCadastrosAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, AtoEDocumentoConferidos ato, OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoAptaACongelar> daConfiguracao =
            ConfiguracaoAptaACongelar.Conferir(processo.Id, origem.DeclaracaoConferida(processo), lidos.Cadastros);
        OperacaoConferida daOperacao = await operacao
            .ConferirAsync(processo, edital, ato, origem, lidos, cancellationToken)
            .ConfigureAwait(false);

        return Resultado(daConfiguracao, daOperacao, processo, ato, origem, lidos);
    }

    // Os identificadores se tiram antes da conversão, porque leem o índice padrão que a causa emitiu e o ponteiro o troca pela posição de origem.
    // A posição de origem vem da operação: a do documento enviado na retificação, e a da própria declaração na publicação.
    internal static IReadOnlyList<FieldError> NoDocumento(IReadOnlyList<FieldError> causas, ConfiguracaoDeclarada declaracao, OrigemDoCongelamento origem) =>
        PonteiroNoDocumento.Converter(IdentificacaoDosItensDaCausa.Identificar(causas, declaracao), origem.OrigemDasCausas(declaracao));

    // O fuso ausente é defeito de instalação (500), e não causa da configuração: recusa sozinho, sem ler os demais cadastros.
    private async Task<Result<(TimeZoneInfo Fuso, Result<CatalogoERecopia> Vivo)>> LerOFusoEOCatalogoAsync(
        ProcessoSeletivo processo, OrigemDoCongelamento origem, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> fuso = resolvedorFuso.Resolver();
        if (fuso.IsFailure)
        {
            return Result<(TimeZoneInfo, Result<CatalogoERecopia>)>.ValidationFailure(fuso.Errors);
        }

        Result<CatalogoERecopia> vivo = await LerOCatalogoEARecopiaAsync(processo, origem, cancellationToken).ConfigureAwait(false);
        return vivo.Error?.Code == ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel
            ? Result<(TimeZoneInfo, Result<CatalogoERecopia>)>.Failure(vivo.Error)
            : Result<(TimeZoneInfo, Result<CatalogoERecopia>)>.Success((fuso.Value!, vivo));
    }

    private async Task<Result<ConfiguracaoConferida>> RecusarPelosCadastrosAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, AtoEDocumentoConferidos ato, OrigemDoCongelamento origem,
        IReadOnlyList<FieldError> causas, CancellationToken cancellationToken)
    {
        (IReadOnlyList<FieldError> DoPedido, CondicoesConferidas Condicoes) conferidas = await operacao.ConferirComCadastroRecusadoAsync(processo, edital, ato, origem, cancellationToken).ConfigureAwait(false);
        return Result<ConfiguracaoConferida>.ValidationFailure(
            NaOrdemDaResposta(causas, conferidas.DoPedido, [], conferidas.Condicoes, origem.DeclaracaoConferida(processo), origem));
    }

    // O catálogo com a cópia refeita dos dados do item e os tipos que a versão vigente já congelou são leituras independentes e acumulam as causas.
    private async Task<Result<LeiturasDoCongelamento>> ConcluirLeituraAsync(
        ProcessoSeletivo processo, ReferenciasDaOperacao referencias, OrigemDoCongelamento origem, TimeZoneInfo fuso,
        Result<CatalogoERecopia> vivo, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<string, TipoDeAtoCongelado>> jaCongelados = origem.TiposJaCongelados();
        if (vivo.IsFailure || jaCongelados.IsFailure)
        {
            IReadOnlyList<FieldError> daAprovacao = vivo.IsSuccess ? vivo.Value!.CausasDaAprovacao : [];
            IReadOnlyList<FieldError> dosFormatos = vivo.IsSuccess ? vivo.Value!.Recopiado.RecusasDosFormatos : [];
            return Result<LeiturasDoCongelamento>.ValidationFailure([.. daAprovacao.Concat(vivo.Errors).Concat(dosFormatos).Concat(jaCongelados.Errors).Distinct()]);
        }

        CadastrosDaConfiguracao lidos = await cadastros.LerAsync(processo, referencias, origem, jaCongelados.Value!, vivo.Value!, cancellationToken).ConfigureAwait(false);
        return Result<LeiturasDoCongelamento>.Success(
            new LeiturasDoCongelamento(vivo.Value!.Catalogo, vivo.Value.Recopiado, fuso, lidos, vivo.Value.CausasDaAprovacao));
    }

    // A recópia roda sempre, com a aprovação conferida ou não: a proteção que a aprovação recusa fica de fora das pendências que a
    // leem, e a recusa dela sai na frente das demais.
    private async Task<Result<CatalogoERecopia>> LerOCatalogoEARecopiaAsync(
        ProcessoSeletivo processo, OrigemDoCongelamento origem, CancellationToken cancellationToken)
    {
        CatalogoVivo catalogo = await catalogos.LerAsync(processo, cancellationToken).ConfigureAwait(false);
        Result<MunicipiosConferidosNoGeo> conferidos = await municipios.ConferirAsync(processo.ProvaPresencial, cancellationToken).ConfigureAwait(false);
        if (conferidos.IsFailure)
        {
            return Result<CatalogoERecopia>.Failure(conferidos.Error!);
        }

        IReadOnlyList<FieldError> daAprovacao = ConferenciaDaAprovacaoDaProtecao.Conferir(processo, catalogo.TiposVivos, catalogo.Dados).Errors;
        Result<RecopiadoAoCongelar> recopiado = await recopia.RecopiarAsync(processo, catalogo, origem, conferidos.Value!, cancellationToken).ConfigureAwait(false);

        return recopiado.IsFailure
            ? Result<CatalogoERecopia>.ValidationFailure([.. daAprovacao, .. recopiado.Errors])
            : Result<CatalogoERecopia>.Success(new CatalogoERecopia(catalogo, recopiado.Value!, daAprovacao, conferidos.Value!));
    }

    private static Result<ConfiguracaoConferida> Resultado(
        Result<ConfiguracaoAptaACongelar> daConfiguracao,
        OperacaoConferida daOperacao,
        ProcessoSeletivo processo,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos)
    {
        ConfiguracaoDeclarada declaracao = origem.DeclaracaoConferida(processo);
        IReadOnlyList<FieldError> causas = NaOrdemDaResposta(
            [.. lidos.CausasDaAprovacao, .. lidos.Recopiado.RecusasDosFormatos, .. daConfiguracao.Errors, .. daOperacao.CausasDosDocumentos],
            daOperacao.CausasDoPedido, daOperacao.CausasDosDados, daOperacao.Condicoes, declaracao, origem);

        return causas.Count > 0
            ? Result<ConfiguracaoConferida>.ValidationFailure(causas)
            : Result<ConfiguracaoConferida>.Success(
                new ConfiguracaoConferida(Entrada(processo, ato, origem, lidos, daOperacao), daConfiguracao.Value!, lidos.Cadastros));
    }

    private static IReadOnlyList<FieldError> NaOrdemDaResposta(
        IReadOnlyList<FieldError> antesDoPedido, IReadOnlyList<FieldError> doPedido, IReadOnlyList<FieldError> dosDados,
        CondicoesConferidas condicoes, ConfiguracaoDeclarada declaracao, OrigemDoCongelamento origem) =>
    [
        .. NoDocumento(antesDoPedido, declaracao, origem),
        .. doPedido,
        .. NoDocumento([.. dosDados, .. condicoes.Prazos], declaracao, origem),
        .. condicoes.CiclosNovos,
        .. condicoes.Alteracoes,
    ];

    private static EntradaCanonicalizacao Entrada(
        ProcessoSeletivo processo, AtoEDocumentoConferidos ato, OrigemDoCongelamento origem, LeiturasDoCongelamento lidos, OperacaoConferida daOperacao) =>
        new(
            processo, daOperacao.Documentos.Dados!, ato.Documento.HashSha256!, lidos.Fuso.Id,
            origem.Retificacao, daOperacao.Documentos.Conformidade,
            new DadosDeCatalogoDaConfiguracaoPublicada(
                MetadadosDadosCongelados: daOperacao.Dados.Metadados,
                ValoresSelecionaveisCongelados: daOperacao.Dados.Valores,
                AgregadosDosGrupos: daOperacao.Dados.Agregados,
                ApresentacaoDosPressupostos: daOperacao.Dados.Avaliavel!.ApresentacaoDosPressupostos,
                TiposDeAtoCongelados: daOperacao.Documentos.TiposDeAto,
                DadosDerivadosCongelados: lidos.Recopiado.Protecao.DadosDerivados,
                ModelosDasExigencias: ModelosDasExigenciasAoCongelar.Montar(processo.DocumentosExigidos, lidos.Catalogo.ModelosAtivos)))
        {
            Configuracao = processo.Declaracao([.. lidos.Cadastros.MotivosEscolhidos
                .QueCompoemAVersao(LugaresDaDecisao.Da(processo.Declaracao())).Select(MotivoDeDecisaoDeclarado.DaEscolha)]),
        };

}

internal sealed record DocumentoDaConfiguracaoConferido(
    ConfiguracaoAptaACongelar ConfiguracaoApta, ConferenciaDoDocumento Documento, LeiturasDoCongelamento Leituras);
