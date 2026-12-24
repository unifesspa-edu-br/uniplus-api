namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que o pedido de parecer diz sobre o cadastro que quem avalia abriu.</summary>
/// <param name="ProcessoSeletivoId">O processo do cadastro.</param>
/// <param name="AtoAutorizado">A banca, na versão da configuração em que o acesso foi decidido.</param>
/// <param name="AvaliacaoId">O cadastro.</param>
/// <param name="Precondicao">A versão do cadastro que foi lida.</param>
/// <param name="VersaoDasMarcacoes">A versão das marcações salvas que foi lida; nula quando não havia marcação salva.</param>
internal sealed record PedidoSobreOCadastro(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, string? VersaoDasMarcacoes);

/// <summary>
/// O que se leu do cadastro depois dos bloqueios. O reenvio da pessoa convocada não altera a avaliação: só os comprovantes lidos
/// depois dos bloqueios mostram que ele aconteceu.
/// </summary>
/// <param name="Itens">Os documentos que cabe à banca decidir.</param>
/// <param name="ComprovantesDaRevisao">Os comprovantes de que a leitura saiu, que formam a versão do cadastro.</param>
/// <param name="EnviouNestaConvocacao">Se algum formulário foi enviado nesta convocação.</param>
/// <param name="EnvioDepoisDaLeitura">Se chegou um envio depois que os documentos foram lidos.</param>
internal sealed record DocumentosRelidos(ItensDaAnalise Itens, IReadOnlyCollection<Guid> ComprovantesDaRevisao,
    bool EnviouNestaConvocacao, bool EnvioDepoisDaLeitura = false);

/// <param name="Encaminhamento">A convocação que a banca recebeu.</param>
/// <param name="Documentos">Nulo quando não foram lidos, porque o cadastro não estava com quem registra.</param>
/// <param name="VersaoDasMarcacoesGravada">A versão das marcações salvas agora; nula quando não há marcação salva.</param>
internal sealed record CadastroRelido(
    EncaminhamentoDaConvocacao Encaminhamento, DocumentosRelidos? Documentos, string? VersaoDasMarcacoesGravada);

/// <summary>O cadastro que pode receber o parecer e a designação de quem o assina.</summary>
internal sealed record CadastroLiberado(AvaliacaoDaConvocacao Avaliacao, DesignacaoNaBanca Designacao);

/// <summary>
/// Confere, com os bloqueios já tomados, se o cadastro pode receber o parecer. A designação que mudou e o cadastro não encontrado
/// impedem o resto e saem sozinhos. As recusas pela situação saem juntas. Só sem elas se confere a versão lida do cadastro, e depois
/// a das marcações salvas. A consulta do cadastro lê a mesma situação sem bloqueios, para avisar antes; quem decide é o registro.
/// A inscrição cancelada só é recusada no registro: a consulta do cadastro dela continua disponível.
/// </summary>
public sealed class ConferenciaDoEstadoParaOParecer(DesignacaoDeQuemAvaliaSobTrava quemAvalia, IAvaliacoesDaConvocacaoRepository avaliacoes,
    ConfiguracaoVigenteDoProcesso configuracoes, ResultadoPublicadoDaChamada resultado, InicioDaAnaliseDaConvocacao inicioDaAnalise,
    IInscricaoRepository inscricoes)
{
    internal async Task<Result<CadastroLiberado>> ConferirAsync(PedidoSobreOCadastro pedido, CadastroRelido relido, PessoaDaBanca pessoa,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? designacao = await quemAvalia
            .ConferirAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId, pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (designacao is null)
        {
            return Result<CadastroLiberado>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        AvaliacaoDaConvocacao? avaliacao = await EncontrarAsync(pedido, cancellationToken).ConfigureAwait(false);
        return avaliacao is null
            ? Result<CadastroLiberado>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await ConferirCadastroAsync(pedido, relido, new(avaliacao, designacao), instante, cancellationToken).ConfigureAwait(false);
    }

    // A banca que, na versão da chamada, não distribui cadastros não tem este cadastro.
    private async Task<AvaliacaoDaConvocacao?> EncontrarAsync(PedidoSobreOCadastro pedido, CancellationToken cancellationToken)
    {
        CadastroNaBanca? cadastro = await avaliacoes
            .ObterNaBancaAsync(pedido.AvaliacaoId, pedido.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null)
        {
            return null;
        }

        BancaDaEtapa? banca = await ConfiguracaoDaBancaDoAto.BancaDaChamadaAsync(configuracoes, pedido.AtoAutorizado,
            pedido.ProcessoSeletivoId, cadastro.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return banca is null ? null : cadastro.Avaliacao;
    }

    private async Task<Result<CadastroLiberado>> ConferirCadastroAsync(PedidoSobreOCadastro pedido, CadastroRelido relido,
        CadastroLiberado cadastro, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result situacao = await ConferirSituacaoAsync(pedido, relido, cadastro, instante, cancellationToken)
            .ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<CadastroLiberado>.ValidationFailure(situacao.Errors);
        }

        return RecusaPorLeituraDesatualizada(pedido, relido, cadastro.Avaliacao) is { } desatualizada
            ? Result<CadastroLiberado>.Failure(desatualizada)
            : Result<CadastroLiberado>.Success(cadastro);
    }

    /// <summary>Falha quando a configuração, a publicação ou o prazo de envio não podem ser lidos; essa falha sai sozinha.</summary>
    internal async Task<Result<SituacaoParaOParecer>> LerSituacaoAsync(AtoAutorizadoDaBanca ato,
        EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(encaminhamento.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<SituacaoParaOParecer>.Failure(vigente.Error!);
        }

        Result<bool> publicado = await resultado
            .VerificarAsync(Banca(ato, encaminhamento), vigente.Value!, cancellationToken).ConfigureAwait(false);
        return publicado.IsFailure
            ? Result<SituacaoParaOParecer>.Failure(publicado.Error!)
            : await ComOInicioDaAnaliseAsync(
                (ato.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId), publicado.Value),
                encaminhamento, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<SituacaoParaOParecer>> ComOInicioDaAnaliseAsync((DomainError? ConfiguracaoMudou, bool Publicado) lida,
        EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<InicioDaAnalise> inicio = await inicioDaAnalise
            .LerAsync(encaminhamento, instante, cancellationToken).ConfigureAwait(false);
        return inicio.IsFailure
            ? Result<SituacaoParaOParecer>.Failure(inicio.Error!)
            : Result<SituacaoParaOParecer>.Success(new(lida.ConfiguracaoMudou, lida.Publicado, inicio.Value!));
    }

    private async Task<Result> ConferirSituacaoAsync(PedidoSobreOCadastro pedido, CadastroRelido relido, CadastroLiberado cadastro,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoParaOParecer> situacao = await LerSituacaoAsync(pedido.AtoAutorizado, relido.Encaminhamento, instante, cancellationToken)
            .ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result.Failure(situacao.Error!);
        }

        DomainError? cancelada = await RecusaDaInscricaoCanceladaAsync(relido.Encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return Juntas([
            .. situacao.Value!.Recusas(cadastro.Avaliacao, cadastro.Designacao.Id, relido.Documentos),
            .. cancelada is null ? Array.Empty<DomainError>() : [cancelada],
        ]);
    }

    private async Task<DomainError?> RecusaDaInscricaoCanceladaAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        VinculoDaInscricao inscricao = await inscricoes.ObterVinculoAsync(inscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A inscrição {inscricaoId} do cadastro não foi encontrada.");
        return inscricao.ConferirNaoCancelada();
    }

    private static BancaNaChamada Banca(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => new(
        encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, ato.Vinculos.BancaId, ato.TipoFaseOrigemId, ato.Vinculos.EtapaId);

    private static Result Juntas(DomainError[] recusas)
    {
        FieldError[] ocorridas = [.. recusas.Select(static recusa => new FieldError(null, recusa))];
        return ocorridas.Length == 0 ? Result.Success() : Result.ValidationFailure(ocorridas);
    }

    private DomainError? RecusaPorLeituraDesatualizada(PedidoSobreOCadastro pedido, CadastroRelido relido, AvaliacaoDaConvocacao avaliacao)
    {
        // Sem os documentos lidos, o cadastro passou a estar com a pessoa depois que ela o abriu; com um envio depois da leitura,
        // os documentos conferidos já não são os atuais.
        DomainError? doCadastro = relido.Documentos is null or { EnvioDepoisDaLeitura: true }
            ? AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou()
            : RevisaoDoCadastro.RecusaDaPrecondicao(
                pedido.Precondicao, avaliacoes.ObterVersaoDaLinha(avaliacao), relido.Documentos.ComprovantesDaRevisao);
        bool marcacoesMudaram = !string.Equals(pedido.VersaoDasMarcacoes, relido.VersaoDasMarcacoesGravada, StringComparison.Ordinal);
        return doCadastro ?? (marcacoesMudaram ? ConferenciaDaBancaErrors.AlteradaEmOutraAba() : null);
    }
}
