namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

/// <summary>O que a conferência da operação resolveu, e as causas que recusaram o que ela não resolveu.</summary>
internal sealed record OperacaoConferida(
    DocumentosConferidos Documentos, DadosConferidos Dados, CondicoesConferidas Condicoes)
{
    /// <summary>As causas que apontam o documento da configuração: o edital e os documentos, na ordem da conferência.</summary>
    public IReadOnlyList<FieldError> CausasDosDocumentos => Documentos.Causas;

    /// <summary>As causas que apontam o campo do pedido, e não o documento da configuração.</summary>
    public IReadOnlyList<FieldError> CausasDoPedido => Documentos.CausasDoPedido;

    /// <summary>As causas dos dados que a versão congela.</summary>
    public IReadOnlyList<FieldError> CausasDosDados => Dados.Causas;

    /// <summary>As diferenças do documento que o corte da retificação recusa, já com o ponteiro do documento enviado.</summary>
    public IReadOnlyList<FieldError> CausasDoCorte => Condicoes.Alteracoes;

    /// <summary>As recusas das regras de prazo, no caminho padrão da configuração.</summary>
    public IReadOnlyList<FieldError> CausasDosPrazos => Condicoes.Prazos;

    /// <summary>As recusas do ciclo novo: sem campo, ou no item do pedido (<c>ciclosNovos[i]</c>), nunca no documento.</summary>
    public IReadOnlyList<FieldError> CausasDosCiclosNovos => Condicoes.CiclosNovos;
}

/// <summary>
/// O que só a operação confere sobre a configuração já conferida: o edital e os documentos, os dados que a versão congela e,
/// na retificação, as condições dela.
/// Cada conferência roda sempre e acumula a sua causa; só deixa de rodar a que lê o dado que
/// outra recusou (<see cref="ConferenciaDosDocumentosDaOperacao"/> e <see cref="ConferenciaDosDadosDaVersao"/>).
/// Se os cadastros forem recusados, ainda confere os anexos enviados e o período de inscrição.
/// </summary>
public sealed class ConferenciaDaOperacaoAoCongelar(
    ConferenciaDosDocumentosDaOperacao documentos,
    ConferenciaDasCondicoesDaRetificacao condicoes)
{
    internal async Task<IReadOnlyList<FieldError>> ConferirComCadastroRecusadoAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, OrigemDoCongelamento origem, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> dosAnexos = edital.Anexos is null
            ? []
            : (await documentos.ConferirOsAnexosAsync(processo, edital, origem, cancellationToken).ConfigureAwait(false)).Recusas;
        PeriodoDeInscricaoConferido periodo = ResolucaoDoPeriodoDeInscricao.Resolver(processo, edital.PeriodoInscricaoInicio, edital.PeriodoInscricaoFim);
        return [.. dosAnexos, .. periodo.Recusas];
    }

    internal async Task<OperacaoConferida> ConferirAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        LeiturasDoCongelamento lidos,
        CancellationToken cancellationToken)
    {
        DocumentosConferidos doEdital = await documentos.ConferirAsync(processo, edital, ato, origem, lidos, cancellationToken).ConfigureAwait(false);
        DadosConferidos dosDados = ConferenciaDosDadosDaVersao.Conferir(processo, lidos);
        CondicoesConferidas dasCondicoes = await origem
            .ConferirCondicoesAsync(condicoes, processo, ato.Publicacao, cancellationToken)
            .ConfigureAwait(false);

        return new OperacaoConferida(doEdital, dosDados, dasCondicoes);
    }
}
