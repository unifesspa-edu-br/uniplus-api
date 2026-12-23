namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Domain.ValueObjects;

using Kernel.Results;

using Permissoes;

using Services.AcessoPelaBanca;
using Services.AtribuicaoDosCadastros;
using Services.CadastrosDaBanca;

/// <summary>O que o registro sobre o cadastro precisa dos documentos dele.</summary>
internal sealed record DocumentosDoParecer(ItensDaAnalise Itens, IReadOnlyCollection<Guid> ItensSemAcesso,
    IReadOnlyCollection<ArquivosDoItem> Arquivos, IReadOnlyCollection<Guid> ComprovantesDaRevisao, CadastroAbertoParaLer Aberto)
{
    internal ConteudoDoCadastro Conteudo => Aberto.Conteudo;
}

/// <summary>A leitura feita antes das travas; sem documentos quando o cadastro não estava com quem registra.</summary>
internal sealed record CadastroLidoAntesDasTravas(AvaliacaoDaConvocacao Avaliacao,
    EncaminhamentoDaConvocacao Encaminhamento, DocumentosDoParecer? Documentos, EnviosVistos? Envios)
{
    /// <summary>Os documentos lidos, com a informação de se chegou envio depois deles; chamado já com os bloqueios tomados.</summary>
    internal async Task<DocumentosRelidos?> RelerAsync(EnviosDaInscricao envios, CancellationToken cancellationToken)
    {
        if (this is not { Documentos: { } documentos, Envios: { } vistos })
        {
            return null;
        }

        bool chegouOutro = await envios.ChegouOutroDepoisAsync(vistos, cancellationToken).ConfigureAwait(false);
        return new(documentos.Itens, documentos.ComprovantesDaRevisao, documentos.Conteudo.EscolhaDaListaId,
            documentos.Conteudo.Documentos.EnviadoEm is not null, EnvioDepoisDaLeitura: chegouOutro);
    }
}

public sealed class LeituraDoCadastroAntesDasTravas(QuemLeOsCadastros quemLe, ICadastrosDaBancaReader reader,
    AcessoAoCadastro acessoAoCadastro, ConteudoLidoPelaBanca conteudos, EnviosDaInscricao envios)
{
    internal async Task<Result<CadastroLidoAntesDasTravas>> LerAsync(AtoAutorizadoDaBanca ato, Guid processoSeletivoId, Guid avaliacaoId,
        BancaDoCadastro daBanca, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarAsync(ato, processoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure)
        {
            return Result<CadastroLidoAntesDasTravas>.ValidationFailure(leitor.Errors);
        }

        // O cadastro que está com outra pessoa se recusa como tal, e não como inexistente.
        CadastroRecebido? cadastro = await reader
            .ObterAsync(leitor.Value!.Visiveis, avaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<CadastroLidoAntesDasTravas>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await LerDoCadastroAsync((ato, daBanca), leitor.Value!, cadastro, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLidoAntesDasTravas>> LerDoCadastroAsync(
        (AtoAutorizadoDaBanca Ato, BancaDoCadastro DaBanca) operacao, LeitorDosCadastros leitor, CadastroRecebido cadastro,
        CancellationToken cancellationToken)
    {
        // O acesso à inscrição se confere antes de qualquer resposta sobre o cadastro.
        DomainError? semAcesso = await acessoAoCadastro.RecusaDoAcessoAInscricaoAsync(
            operacao.Ato, cadastro.Encaminhamento, PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken).ConfigureAwait(false);
        if (semAcesso is not null)
        {
            return Result<CadastroLidoAntesDasTravas>.Failure(semAcesso);
        }

        return leitor.EstaCom(cadastro.Avaliacao)
            ? await LerDeQuemEstaComEleAsync(operacao.DaBanca, leitor, cadastro, cancellationToken).ConfigureAwait(false)
            : Result<CadastroLidoAntesDasTravas>.Success(new(cadastro.Avaliacao, cadastro.Encaminhamento, null, null));
    }

    private async Task<Result<CadastroLidoAntesDasTravas>> LerDeQuemEstaComEleAsync(BancaDoCadastro daBanca,
        LeitorDosCadastros leitor, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        Result<CadastroNaVersao> permitido = await acessoAoCadastro
            .NaVersaoDaChamadaAsync(cadastro, daBanca, cancellationToken).ConfigureAwait(false);
        return permitido.IsFailure
            ? Result<CadastroLidoAntesDasTravas>.ValidationFailure(permitido.Errors)
            : await LerComOsEnviosAsync(leitor, cadastro.Avaliacao, permitido.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLidoAntesDasTravas>> LerComOsEnviosAsync(LeitorDosCadastros leitor,
        AvaliacaoDaConvocacao avaliacao, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        // Contados antes da leitura: um envio durante ela também aparece como mudança.
        EnviosVistos vistos = await envios.LerAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        Result<DocumentosDoParecer> lidos = await LerDocumentosAsync(leitor, avaliacao, cadastro, cancellationToken)
            .ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<CadastroLidoAntesDasTravas>.ValidationFailure(lidos.Errors)
            : Result<CadastroLidoAntesDasTravas>.Success(new(avaliacao, encaminhamento, lidos.Value!, vistos));
    }

    // Os documentos e os comprovantes são os da mesma leitura que a consulta do cadastro mostra, e dão o mesmo ETag.
    private async Task<Result<DocumentosDoParecer>> LerDocumentosAsync(LeitorDosCadastros leitor,
        AvaliacaoDaConvocacao avaliacao, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        Result<ConteudoDoCadastro> conteudo = await conteudos
            .LerAsync(avaliacao.Id, cadastro, leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<DocumentosDoParecer>.ValidationFailure(conteudo.Errors)
            : Result<DocumentosDoParecer>.Success(DoParecer(new(leitor, avaliacao, cadastro, conteudo.Value!)));
    }

    private static DocumentosDoParecer DoParecer(CadastroAbertoParaLer aberto)
    {
        ItensDoCadastro itens = aberto.Conteudo.Documentos;
        // O formulário que nunca foi enviado não tem comprovante: o item guarda o envio mais recente que foi considerado.
        Guid ultimoEnvio = itens.Lido.ComprovantesVigentes.DefaultIfEmpty().Max();
        return new(itens.Analise,
            itens.ItensSemAcesso(),
            [.. itens.Lido.Documentos.Select(documento => new ArquivosDoItem(itens.ItemDe(documento),
                documento.Comprovante?.Id ?? ultimoEnvio, [.. documento.Arquivos.Select(static arquivo => arquivo.HashSha256)]))],
            itens.Lido.ComprovantesDaRevisao, aberto);
    }
}
